using System.Reflection;
using MediatR;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using TimeKeeper.DataAccess.Entities;
using TimeKeeper.Domain.Commands;
using TimeKeeper.Domain.Services;
using Xunit;
using Model = TimeKeeper.Domain.Models.TimeEntry;

namespace TimeKeeper.Domain.Tests;

public class TimeEntryWorkflowSqlTests
{
    private const string Html = "<p><strong>Completed</strong></p><ul><li><a href=\"https://example.invalid\">Details</a></li></ul>";

    [Theory]
    [InlineData(false, false, false)]
    [InlineData(false, true, false)]
    [InlineData(true, false, false)]
    [InlineData(true, true, true)]
    public async Task CompletionPreservesIdentityHtmlUtcAndUnrelatedRows(bool review, bool alreadyReview, bool open)
    {
        await using var db = await Database.Create();
        await using var context = db.Context();
        var entry = await Seed(context, alreadyReview, open);
        var originalStart = entry.StartWork;
        var originalCreated = entry.CreatedDate;
        var unrelatedEntry = await context.TimeEntries.AsNoTracking().SingleAsync(e => e.Id != entry.Id);
        var unrelatedItem = await context.WorkItems.AsNoTracking().SingleAsync(w => w.Id != entry.WorkItemId);
        var before = DateTime.UtcNow.AddMilliseconds(-5);
        var result = await Handler(context).Handle(new EndWorkOnWorkItem(
            new Model { Id = entry.Id, WorkItemId = unrelatedItem.Id, Accomplishment = Html },
            "workflow", review, PreserveWorkItemStatus: true), default);
        var after = DateTime.UtcNow.AddMilliseconds(5);
        Assert.NotNull(result);
        await using var fresh = db.Context();
        var saved = await fresh.TimeEntries.SingleAsync(e => e.Id == entry.Id);
        var item = await fresh.WorkItems.SingleAsync(w => w.Id == entry.WorkItemId);
        Assert.Equal(Html, saved.Accomplishment);
        Assert.InRange(saved.EndWork!.Value, before, after);
        Assert.InRange(saved.UpdatedDate, before, after);
        Assert.Equal(originalStart, saved.StartWork);
        Assert.Equal(originalCreated, saved.CreatedDate);
        Assert.Equal(entry.LaborerId, saved.LaborerId);
        Assert.Equal(entry.WorkItemId, saved.WorkItemId);
        Assert.Equal("workflow", saved.UpdatedBy);
        Assert.Equal(open, item.IsOpen);
        Assert.Equal(review || alreadyReview, item.IsInReview);
        var otherEntry = await fresh.TimeEntries.SingleAsync(e => e.Id == unrelatedEntry.Id);
        var otherItem = await fresh.WorkItems.SingleAsync(w => w.Id == unrelatedItem.Id);
        Assert.Equal(unrelatedEntry.Accomplishment, otherEntry.Accomplishment);
        Assert.Equal(unrelatedEntry.EndWork, otherEntry.EndWork);
        Assert.Equal(unrelatedEntry.UpdatedDate, otherEntry.UpdatedDate);
        Assert.Equal(unrelatedItem.IsInReview, otherItem.IsInReview);
        Assert.Equal(unrelatedItem.IsOpen, otherItem.IsOpen);
    }

    [SqlServerFact]
    public async Task FailedCompletionAndReviewAreAtomicAndMissingIdentityReturnsNull()
    {
        await using var db = await Database.Create();
        var failure = new FailSave();
        await using var context = db.Context(failure);
        var entry = await Seed(context, false, false);
        failure.Fail = true;
        await Assert.ThrowsAsync<InvalidOperationException>(() => Handler(context).Handle(
            new EndWorkOnWorkItem(new Model { Id = entry.Id, Accomplishment = Html }, "workflow", true,
                PreserveWorkItemStatus: true), default));
        Assert.Empty(context.ChangeTracker.Entries());
        await using var fresh = db.Context();
        var saved = await fresh.TimeEntries.SingleAsync(e => e.Id == entry.Id);
        Assert.Null(saved.EndWork);
        Assert.Equal("Original", saved.Accomplishment);
        Assert.False((await fresh.WorkItems.SingleAsync(w => w.Id == entry.WorkItemId)).IsInReview);
        Assert.Null(await Handler(context).Handle(new EndWorkOnWorkItem(new Model { Id = int.MaxValue }, "workflow"), default));
        await context.SaveChangesAsync();
        Assert.Null((await fresh.TimeEntries.AsNoTracking().SingleAsync(e => e.Id == entry.Id)).EndWork);
    }

    [SqlServerFact]
    public async Task LegacyOptionsStillReopenClearReviewOrCloseAndSubmit()
    {
        await using var db = await Database.Create();
        await using var context = db.Context();
        var entry = await Seed(context, true, false);
        await Handler(context).Handle(new EndWorkOnWorkItem(new Model { Id = entry.Id }, "legacy"), default);
        await using (var fresh = db.Context())
        {
            var item = await fresh.WorkItems.SingleAsync(w => w.Id == entry.WorkItemId);
            Assert.True(item.IsOpen);
            Assert.False(item.IsInReview);
        }
        await Handler(context).Handle(new EndWorkOnWorkItem(new Model { Id = entry.Id }, "legacy", true, true), default);
        await using var final = db.Context();
        var closed = await final.WorkItems.SingleAsync(w => w.Id == entry.WorkItemId);
        Assert.False(closed.IsOpen);
        Assert.True(closed.IsInReview);
    }

    [SqlServerFact]
    public async Task StartUsesUtcAuditAndExistingActiveGuard()
    {
        await using var db = await Database.Create();
        await using var context = db.Context();
        var entry = await Seed(context, false, true);
        var mediator = DispatchProxy.Create<IMediator, MediatorProxy>();
        var proxy = (MediatorProxy)(object)mediator;
        var handler = new TimeEntryCommandHandler(context, new(mediator));
        proxy.Active = new Model { Id = entry.Id };
        var user = new TimeKeeper.Domain.Models.Laborer { Id = entry.LaborerId, Username = "workflow" };
        var draft = new Model { WorkItemId = entry.WorkItemId };
        await Assert.ThrowsAsync<SystemException>(() => handler.Handle(new StartWorkOnWorkItem(draft, user), default));
        Assert.Equal(2, await context.TimeEntries.CountAsync());
        await handler.Handle(new EndWorkOnWorkItem(new Model { Id = entry.Id }, "workflow", PreserveWorkItemStatus: true), default);
        proxy.Active = null;
        var before = DateTime.UtcNow.AddMilliseconds(-5);
        var result = await handler.Handle(new StartWorkOnWorkItem(draft, user), default);
        var after = DateTime.UtcNow.AddMilliseconds(5);
        await using var fresh = db.Context();
        var saved = await fresh.TimeEntries.SingleAsync(e => e.Id == result.Id);
        Assert.InRange(saved.StartWork!.Value, before, after);
        Assert.InRange(saved.CreatedDate, before, after);
        Assert.InRange(saved.UpdatedDate, before, after);
        Assert.Equal(user.Id, saved.LaborerId);
        Assert.Equal(user.Username, saved.CreatedBy);
        Assert.Equal(user.Username, saved.UpdatedBy);
        Assert.Null(saved.EndWork);
        Assert.Equal(3, await fresh.TimeEntries.CountAsync());
    }

    [SqlServerFact]
    public async Task FailedStartDoesNotLeakAnInsertIntoRetry()
    {
        await using var db = await Database.Create();
        var failure = new FailSave();
        await using var context = db.Context(failure);
        var entry = await Seed(context, false, true);
        var handler = Handler(context);
        var user = new TimeKeeper.Domain.Models.Laborer { Id = entry.LaborerId, Username = "workflow" };
        await handler.Handle(new EndWorkOnWorkItem(new Model { Id = entry.Id }, "workflow", PreserveWorkItemStatus: true), default);
        failure.Fail = true;
        await Assert.ThrowsAsync<InvalidOperationException>(() => handler.Handle(
            new StartWorkOnWorkItem(new Model { WorkItemId = entry.WorkItemId }, user), default));
        Assert.Empty(context.ChangeTracker.Entries());
        await handler.Handle(new StartWorkOnWorkItem(new Model { WorkItemId = entry.WorkItemId }, user), default);
        await using var fresh = db.Context();
        Assert.Equal(3, await fresh.TimeEntries.CountAsync());
        Assert.Single(await fresh.TimeEntries.Where(e => e.EndWork == null).ToListAsync());
    }

    [Fact]
    public async Task ServiceForwardsCompletionOptionsAndGuardedStartWithoutReimplementingRules()
    {
        var mediator = DispatchProxy.Create<IMediator, MediatorProxy>();
        var proxy = (MediatorProxy)(object)mediator;
        var service = new TimeEntryService(new(mediator));
        var model = new Model { Id = 12, Accomplishment = Html };
        await service.EndWorkOnWorkItem(model, "workflow", true, false, true);
        var command = Assert.IsType<EndWorkOnWorkItem>(proxy.Request);
        Assert.Same(model, command.Model);
        Assert.Equal("workflow", command.Username);
        Assert.True(command.SubmittedForReview);
        Assert.True(command.PreserveWorkItemStatus);
        Assert.False(command.CloseWorkItem);
        await service.EndWorkOnWorkItem(model, "legacy");
        Assert.False(Assert.IsType<EndWorkOnWorkItem>(proxy.Request).PreserveWorkItemStatus);
        var user = new TimeKeeper.Domain.Models.Laborer { Id = 7 };
        await service.StartWorkOnWorkItem(model, user);
        var start = Assert.IsType<StartWorkOnWorkItem>(proxy.Request);
        Assert.Same(model, start.Model);
        Assert.Same(user, start.User);
    }

    private static TimeEntryCommandHandler Handler(TimeKeeperDbContext context) =>
        new(context, new(DispatchProxy.Create<IMediator, MediatorProxy>()));

    private static async Task<TimeEntry> Seed(TimeKeeperDbContext context, bool review, bool open)
    {
        await context.Database.EnsureCreatedAsync();
        var user = new Laborer { FirstName = "Fixture", Email = "fixture@example.invalid", Username = "workflow", Password = "synthetic-fixture" };
        var project = new Project { LongName = "Fixture", ShortName = "Fixture" };
        var type = new WorkItemType { Name = "Workflow fixture", IsEnabled = true };
        var item = new WorkItem { Project = project, Type = type, Title = "Current", IsOpen = true, IsInReview = review };
        var other = new WorkItem { Project = project, Type = type, Title = "Unrelated", IsOpen = true, IsInReview = false };
        var entry = new TimeEntry { Laborer = user, WorkItem = item, StartWork = DateTime.UtcNow.AddHours(-1),
            CreatedDate = DateTime.UtcNow.AddHours(-1), UpdatedDate = DateTime.UtcNow.AddHours(-1),
            CreatedBy = "fixture", UpdatedBy = "fixture", Accomplishment = "Original" };
        context.TimeEntries.AddRange(entry, new TimeEntry { Laborer = user, WorkItem = other,
            StartWork = DateTime.UtcNow.AddDays(-1), EndWork = DateTime.UtcNow.AddDays(-1).AddHours(1),
            CreatedBy = "fixture", UpdatedBy = "fixture", Accomplishment = "Unrelated" });
        await context.SaveChangesAsync();
        item.IsOpen = open;
        await context.SaveChangesAsync();
        await context.Entry(entry).ReloadAsync();
        context.ChangeTracker.Clear();
        return entry;
    }

    public class MediatorProxy : DispatchProxy
    {
        public Model? Active { get; set; }
        public object? Request { get; private set; }
        protected override object? Invoke(MethodInfo? method, object?[]? args)
        {
            this.Request = args?[0];
            return Task.FromResult(this.Active);
        }
    }

    private sealed class FailSave : SaveChangesInterceptor
    {
        public bool Fail { get; set; }
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData data,
            InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (this.Fail) { this.Fail = false; throw new InvalidOperationException("Forced save failure"); }
            return ValueTask.FromResult(result);
        }
    }

    // Uses configured test-server access solely to create and drop this GUID-named database.
    private sealed class Database : IAsyncDisposable
    {
        private string Name { get; } = "TimeKeeper_WorkflowTests_" + Guid.NewGuid().ToString("N");
        private string Master { get; }
        private string Target { get; }
        private Database()
        {
            var builder = new SqlConnectionStringBuilder(TestDatabaseConfiguration.TestConnectionString) { InitialCatalog = "master" };
            this.Master = builder.ConnectionString;
            builder.InitialCatalog = this.Name;
            this.Target = builder.ConnectionString;
        }
        public static async Task<Database> Create()
        {
            var db = new Database();
            await using var connection = new SqlConnection(db.Master);
            await connection.OpenAsync();
            await using var command = new SqlCommand($"CREATE DATABASE [{db.Name}]", connection);
            await command.ExecuteNonQueryAsync();
            return db;
        }
        public TimeKeeperDbContext Context(params IInterceptor[] interceptors) => new(
            new DbContextOptionsBuilder<TimeKeeperDbContext>().UseSqlServer(this.Target).AddInterceptors(interceptors).Options);
        public async ValueTask DisposeAsync()
        {
            SqlConnection.ClearAllPools();
            await using var connection = new SqlConnection(this.Master);
            await connection.OpenAsync();
            await using var command = new SqlCommand($"ALTER DATABASE [{this.Name}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{this.Name}]", connection);
            await command.ExecuteNonQueryAsync();
        }
    }
}

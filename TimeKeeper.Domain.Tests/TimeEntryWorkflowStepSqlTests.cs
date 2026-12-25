using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using TimeKeeper.DataAccess.Entities;
using TimeKeeper.Domain.Commands;
using Role = TimeKeeper.Domain.Enums.WorkflowStepRole;
using TimeKeeper.Domain.Services;
using Xunit;
using Model = TimeKeeper.Domain.Models;
namespace TimeKeeper.Domain.Tests;

// Time entry workflow step tests run against a disposable GUID-named database
// created on the configured TimeKeeperTestDB server and dropped afterwards.
public class TimeEntryWorkflowStepSqlTests
{
    private sealed record Seed(Model.Laborer User, int TypedActivity, int PlainActivity, int[] Steps);

    [Fact]
    public void TimeEntryStepRequestParticipatesInDirtyTrackingAndRevert()
    {
        var entry = new Model.TimeEntry { WorkItemId = 1 };
        entry.TakeSnapshot();
        Assert.False(entry.IsDirty());
        entry.WorkflowStepId = 5;
        Assert.True(entry.IsDirty());
        entry.RevertToSnapshot();
        Assert.Null(entry.WorkflowStepId);
    }

    [SqlServerFact]
    public async Task CreateMovesActivityToAnyStepAndWritesHistoryWithTimeEntryId()
    {
        await using var db = await IsolatedDatabase.Create();
        await using var ctx = db.Context();
        var seed = await SeedData(db, ctx);
        var handler = new TimeEntryCommandHandler(ctx, new TimeEntryServiceOptions(null!));

        var saved = await handler.Handle(new CreateTimeEntry(Entry(seed.TypedActivity, seed.Steps[2]), seed.User), default);

        Assert.Equal(seed.Steps[2], await db.Scalar<int?>($"SELECT WorkflowStepId FROM dbo.WorkItems WHERE ID={seed.TypedActivity}"));
        Assert.Equal(1, await db.Scalar<int>($"SELECT COUNT(*) FROM dbo.WorkItemWorkflowStepHistory WHERE WorkItemId={seed.TypedActivity} AND TimeEntryId={saved!.Id} AND ToWorkflowStepId={seed.Steps[2]}"));

        // Moving backwards is allowed too.
        await handler.Handle(new CreateTimeEntry(Entry(seed.TypedActivity, seed.Steps[0]), seed.User), default);
        Assert.Equal(seed.Steps[0], await db.Scalar<int?>($"SELECT WorkflowStepId FROM dbo.WorkItems WHERE ID={seed.TypedActivity}"));
    }

    [SqlServerFact]
    public async Task UnchangedOrOmittedStepWritesNoHistory()
    {
        await using var db = await IsolatedDatabase.Create();
        await using var ctx = db.Context();
        var seed = await SeedData(db, ctx);
        var handler = new TimeEntryCommandHandler(ctx, new TimeEntryServiceOptions(null!));
        await db.Execute($"UPDATE dbo.WorkItems SET WorkflowStepId={seed.Steps[1]} WHERE ID={seed.TypedActivity}");

        await handler.Handle(new CreateTimeEntry(Entry(seed.TypedActivity, null), seed.User), default);
        await handler.Handle(new CreateTimeEntry(Entry(seed.TypedActivity, seed.Steps[1]), seed.User), default);

        Assert.Equal(0, await db.Scalar<int>("SELECT COUNT(*) FROM dbo.WorkItemWorkflowStepHistory"));
        Assert.Equal(seed.Steps[1], await db.Scalar<int?>($"SELECT WorkflowStepId FROM dbo.WorkItems WHERE ID={seed.TypedActivity}"));
    }

    [SqlServerFact]
    public async Task UpdateMovesStepAndLinksHistoryToEntry()
    {
        await using var db = await IsolatedDatabase.Create();
        await using var ctx = db.Context();
        var seed = await SeedData(db, ctx);
        var handler = new TimeEntryCommandHandler(ctx, new TimeEntryServiceOptions(null!));
        var saved = (await handler.Handle(new CreateTimeEntry(Entry(seed.TypedActivity, null), seed.User), default))!;

        saved.WorkflowStepId = seed.Steps[1];
        saved.Accomplishment = "Changed";
        await handler.Handle(new UpdateTimeEntry(saved, seed.User), default);

        Assert.Equal(seed.Steps[1], await db.Scalar<int?>($"SELECT WorkflowStepId FROM dbo.WorkItems WHERE ID={seed.TypedActivity}"));
        Assert.Equal(1, await db.Scalar<int>($"SELECT COUNT(*) FROM dbo.WorkItemWorkflowStepHistory WHERE TimeEntryId={saved.Id}"));
        Assert.Equal("Changed", await db.Scalar<string>($"SELECT Accomplishment FROM dbo.TimeEntries WHERE ID={saved.Id}"));
    }

    [SqlServerFact]
    public async Task InvalidStepIsRejectedWithoutWriting()
    {
        await using var db = await IsolatedDatabase.Create();
        await using var ctx = db.Context();
        var seed = await SeedData(db, ctx);
        var handler = new TimeEntryCommandHandler(ctx, new TimeEntryServiceOptions(null!));

        await Assert.ThrowsAnyAsync<Exception>(() => handler.Handle(new CreateTimeEntry(Entry(seed.TypedActivity, 987654), seed.User), default));
        // An activity whose type has no workflow cannot take a step.
        await Assert.ThrowsAnyAsync<Exception>(() => handler.Handle(new CreateTimeEntry(Entry(seed.PlainActivity, seed.Steps[0]), seed.User), default));

        Assert.Equal(0, await db.Scalar<int>("SELECT COUNT(*) FROM dbo.TimeEntries"));
        Assert.Equal(0, await db.Scalar<int>("SELECT COUNT(*) FROM dbo.WorkItemWorkflowStepHistory"));
    }

    [SqlServerFact]
    public async Task ActivityWithoutWorkflowStillSavesTimeEntries()
    {
        await using var db = await IsolatedDatabase.Create();
        await using var ctx = db.Context();
        var seed = await SeedData(db, ctx);
        var handler = new TimeEntryCommandHandler(ctx, new TimeEntryServiceOptions(null!));

        await handler.Handle(new CreateTimeEntry(Entry(seed.PlainActivity, null), seed.User), default);

        Assert.Equal(1, await db.Scalar<int>("SELECT COUNT(*) FROM dbo.TimeEntries"));
        Assert.Null(await db.Scalar<int?>($"SELECT WorkflowStepId FROM dbo.WorkItems WHERE ID={seed.PlainActivity}"));
    }

    [SqlServerFact]
    public async Task FailureWhileMovingStepRollsBackEntryStepAndHistory()
    {
        await using var db = await IsolatedDatabase.Create();
        var saves = new SaveCounter();
        await using var ctx = db.Context(saves);
        var seed = await SeedData(db, ctx);
        var handler = new TimeEntryCommandHandler(ctx, new TimeEntryServiceOptions(null!));

        // The first save (the entry) succeeds; the second (step and history) fails.
        saves.FailOnCall = saves.Calls + 2;
        await Assert.ThrowsAsync<InvalidOperationException>(() => handler.Handle(new CreateTimeEntry(Entry(seed.TypedActivity, seed.Steps[1]), seed.User), default));

        Assert.Equal(0, await db.Scalar<int>("SELECT COUNT(*) FROM dbo.TimeEntries"));
        Assert.Equal(0, await db.Scalar<int>("SELECT COUNT(*) FROM dbo.WorkItemWorkflowStepHistory"));
        Assert.Null(await db.Scalar<int?>($"SELECT WorkflowStepId FROM dbo.WorkItems WHERE ID={seed.TypedActivity}"));
    }

    [SqlServerFact]
    public async Task StartAndEndWorkCanMoveStep()
    {
        await using var db = await IsolatedDatabase.Create();
        await using var ctx = db.Context();
        var seed = await SeedData(db, ctx);
        var handler = new TimeEntryCommandHandler(ctx, new TimeEntryServiceOptions(null!));

        var started = await handler.Handle(new StartWorkOnWorkItem(new Model.TimeEntry { WorkItemId = seed.TypedActivity, WorkflowStepId = seed.Steps[1] }, seed.User), default);
        Assert.Equal(seed.Steps[1], await db.Scalar<int?>($"SELECT WorkflowStepId FROM dbo.WorkItems WHERE ID={seed.TypedActivity}"));

        started.WorkflowStepId = seed.Steps[2];
        await handler.Handle(new EndWorkOnWorkItem(started, seed.User.Username), default);

        Assert.Equal(seed.Steps[2], await db.Scalar<int?>($"SELECT WorkflowStepId FROM dbo.WorkItems WHERE ID={seed.TypedActivity}"));
        Assert.Equal(2, await db.Scalar<int>($"SELECT COUNT(*) FROM dbo.WorkItemWorkflowStepHistory WHERE TimeEntryId={started.Id}"));
    }

    [SqlServerFact]
    public async Task SetReviewStateMovesByRoleWithHistory()
    {
        await using var db = await IsolatedDatabase.Create();
        await using var ctx = db.Context();
        var seed = await SeedData(db, ctx);
        var handler = new WorkItemCommandHandler(ctx);

        Assert.True(await handler.Handle(new SetWorkItemReviewState(seed.TypedActivity, true, "tester"), default));
        Assert.Equal(seed.Steps[4], await db.Scalar<int?>($"SELECT WorkflowStepId FROM dbo.WorkItems WHERE ID={seed.TypedActivity}"));
        Assert.True(await handler.Handle(new SetWorkItemReviewState(seed.TypedActivity, false, "tester"), default));
        Assert.Equal(seed.Steps[3], await db.Scalar<int?>($"SELECT WorkflowStepId FROM dbo.WorkItems WHERE ID={seed.TypedActivity}"));
        Assert.Equal(0, await db.Scalar<int>($"SELECT CAST(IsInReview AS int) FROM dbo.WorkItems WHERE ID={seed.TypedActivity}"));
        Assert.Equal(2, await db.Scalar<int>($"SELECT COUNT(*) FROM dbo.WorkItemWorkflowStepHistory WHERE WorkItemId={seed.TypedActivity}"));
    }

    [SqlServerFact]
    public async Task SetReviewStateWithoutWorkflowOnlyChangesIsInReview()
    {
        await using var db = await IsolatedDatabase.Create();
        await using var ctx = db.Context();
        var seed = await SeedData(db, ctx);
        var handler = new WorkItemCommandHandler(ctx);

        Assert.True(await handler.Handle(new SetWorkItemReviewState(seed.PlainActivity, true, "tester"), default));

        Assert.Equal(1, await db.Scalar<int>($"SELECT CAST(IsInReview AS int) FROM dbo.WorkItems WHERE ID={seed.PlainActivity}"));
        Assert.Null(await db.Scalar<int?>($"SELECT WorkflowStepId FROM dbo.WorkItems WHERE ID={seed.PlainActivity}"));
    }

    [SqlServerFact]
    public async Task SetReviewStateRequiresAValidDestinationWhenSeveralStepsHaveTheRole()
    {
        await using var db = await IsolatedDatabase.Create();
        await using var ctx = db.Context();
        var seed = await SeedData(db, ctx);
        await db.Execute($"UPDATE dbo.WorkflowSteps SET WorkflowStepRoleId={(int)Role.InProgress} WHERE Id={seed.Steps[1]}");
        var handler = new WorkItemCommandHandler(ctx);

        Assert.Equal(2, (await handler.Handle(new GetWorkItemRoleSteps(seed.TypedActivity, Role.InProgress), default)).Count);
        await Assert.ThrowsAsync<InvalidOperationException>(() => handler.Handle(new SetWorkItemReviewState(seed.TypedActivity, false, "tester"), default));
        await Assert.ThrowsAsync<InvalidOperationException>(() => handler.Handle(new SetWorkItemReviewState(seed.TypedActivity, false, "tester", seed.Steps[2]), default));
        Assert.True(await handler.Handle(new SetWorkItemReviewState(seed.TypedActivity, false, "tester", seed.Steps[1]), default));
        Assert.Equal(seed.Steps[1], await db.Scalar<int?>($"SELECT WorkflowStepId FROM dbo.WorkItems WHERE ID={seed.TypedActivity}"));
    }

    [SqlServerFact]
    public async Task TimeEntryStepChangesKeepIsInReviewConsistentWithTheStepRole()
    {
        await using var db = await IsolatedDatabase.Create();
        await using var ctx = db.Context();
        var seed = await SeedData(db, ctx);
        var handler = new TimeEntryCommandHandler(ctx, new TimeEntryServiceOptions(null!));
        string flag = $"SELECT CAST(IsInReview AS int) FROM dbo.WorkItems WHERE ID={seed.TypedActivity}";

        // Create into an InReview step sets the flag; Update to a non-review step clears it.
        var saved = (await handler.Handle(new CreateTimeEntry(Entry(seed.TypedActivity, seed.Steps[4]), seed.User), default))!;
        Assert.Equal(1, await db.Scalar<int>(flag));

        saved.WorkflowStepId = seed.Steps[3];
        await handler.Handle(new UpdateTimeEntry(saved, seed.User), default);
        Assert.Equal(0, await db.Scalar<int>(flag));

        // Start and End work follow the same rule.
        var started = await handler.Handle(new StartWorkOnWorkItem(new Model.TimeEntry { WorkItemId = seed.TypedActivity, WorkflowStepId = seed.Steps[4] }, seed.User), default);
        Assert.Equal(1, await db.Scalar<int>(flag));
        started.WorkflowStepId = seed.Steps[2];
        await handler.Handle(new EndWorkOnWorkItem(started, seed.User.Username), default);
        Assert.Equal(0, await db.Scalar<int>(flag));
    }

    [SqlServerFact]
    public async Task TimeEntryWithoutAWorkflowKeepsTheLegacyReviewFlag()
    {
        await using var db = await IsolatedDatabase.Create();
        await using var ctx = db.Context();
        var seed = await SeedData(db, ctx);
        var handler = new TimeEntryCommandHandler(ctx, new TimeEntryServiceOptions(null!));
        await db.Execute($"UPDATE dbo.WorkItems SET IsInReview=1 WHERE ID={seed.PlainActivity}");

        await handler.Handle(new CreateTimeEntry(Entry(seed.PlainActivity, null), seed.User), default);

        Assert.Equal(1, await db.Scalar<int>($"SELECT CAST(IsInReview AS int) FROM dbo.WorkItems WHERE ID={seed.PlainActivity}"));
    }

    [SqlServerFact]
    public async Task EndWorkSubmittedForReviewMovesStepAndFlagTogetherOrNotAtAll()
    {
        await using var db = await IsolatedDatabase.Create();
        await using var ctx = db.Context();
        var seed = await SeedData(db, ctx);
        var handler = new TimeEntryCommandHandler(ctx, new TimeEntryServiceOptions(null!));
        var started = await handler.Handle(new StartWorkOnWorkItem(new Model.TimeEntry { WorkItemId = seed.TypedActivity, WorkflowStepId = seed.Steps[3] }, seed.User), default);

        // An invalid destination leaves the entry running and the activity unchanged.
        await Assert.ThrowsAnyAsync<Exception>(() => handler.Handle(new EndWorkOnWorkItem(
            new Model.TimeEntry { Id = started.Id, Accomplishment = "PR", WorkflowStepId = 987654 }, seed.User.Username, SubmittedForReview: true, PreserveWorkItemStatus: true), default));
        Assert.Null(await db.Scalar<DateTime?>($"SELECT EndWork FROM dbo.TimeEntries WHERE ID={started.Id}"));
        Assert.Equal(seed.Steps[3], await db.Scalar<int?>($"SELECT WorkflowStepId FROM dbo.WorkItems WHERE ID={seed.TypedActivity}"));

        await handler.Handle(new EndWorkOnWorkItem(
            new Model.TimeEntry { Id = started.Id, Accomplishment = "PR", WorkflowStepId = seed.Steps[4] }, seed.User.Username, SubmittedForReview: true, PreserveWorkItemStatus: true), default);

        Assert.NotNull(await db.Scalar<DateTime?>($"SELECT EndWork FROM dbo.TimeEntries WHERE ID={started.Id}"));
        Assert.Equal(seed.Steps[4], await db.Scalar<int?>($"SELECT WorkflowStepId FROM dbo.WorkItems WHERE ID={seed.TypedActivity}"));
        Assert.Equal(1, await db.Scalar<int>($"SELECT CAST(IsInReview AS int) FROM dbo.WorkItems WHERE ID={seed.TypedActivity}"));
    }

    [SqlServerFact]
    public async Task SubmitPrKeepOpenUpdateSavesAccomplishmentAndMovesStepWhileTheEntryKeepsRunning()
    {
        await using var db = await IsolatedDatabase.Create();
        await using var ctx = db.Context();
        var seed = await SeedData(db, ctx);
        var handler = new TimeEntryCommandHandler(ctx, new TimeEntryServiceOptions(null!));
        var started = await handler.Handle(new StartWorkOnWorkItem(new Model.TimeEntry { WorkItemId = seed.TypedActivity, WorkflowStepId = seed.Steps[3] }, seed.User), default);

        // The same draft the Submit PR menu builds when the user keeps the entry open.
        await handler.Handle(new UpdateTimeEntry(new Model.TimeEntry
        {
            Id = started.Id,
            LaborerId = started.LaborerId,
            WorkItemId = started.WorkItemId,
            StartWork = started.StartWork,
            EndWork = null,
            Accomplishment = "PR opened",
            WorkflowStepId = seed.Steps[4]
        }, seed.User), default);

        Assert.Null(await db.Scalar<DateTime?>($"SELECT EndWork FROM dbo.TimeEntries WHERE ID={started.Id}"));
        Assert.Equal("PR opened", await db.Scalar<string>($"SELECT Accomplishment FROM dbo.TimeEntries WHERE ID={started.Id}"));
        Assert.Equal(seed.Steps[4], await db.Scalar<int?>($"SELECT WorkflowStepId FROM dbo.WorkItems WHERE ID={seed.TypedActivity}"));
        Assert.Equal(1, await db.Scalar<int>($"SELECT CAST(IsInReview AS int) FROM dbo.WorkItems WHERE ID={seed.TypedActivity}"));
    }

    [SqlServerFact]
    public async Task SwitchActiveWorkStopsTheRunningEntryAndStartsTheNewOneTogether()
    {
        await using var db = await IsolatedDatabase.Create();
        await using var ctx = db.Context();
        var seed = await SeedData(db, ctx);
        var handler = new TimeEntryCommandHandler(ctx, new TimeEntryServiceOptions(null!));
        var running = await handler.Handle(new StartWorkOnWorkItem(new Model.TimeEntry { WorkItemId = seed.PlainActivity }, seed.User), default);

        var started = await handler.Handle(new SwitchActiveWork(running,
            new Model.TimeEntry { WorkItemId = seed.TypedActivity, StartWork = DateTime.UtcNow, WorkflowStepId = seed.Steps[3] }, seed.User), default);

        Assert.NotNull(await db.Scalar<DateTime?>($"SELECT EndWork FROM dbo.TimeEntries WHERE ID={running.Id}"));
        Assert.Null(await db.Scalar<DateTime?>($"SELECT EndWork FROM dbo.TimeEntries WHERE ID={started.Id}"));
        Assert.Equal(seed.Steps[3], await db.Scalar<int?>($"SELECT WorkflowStepId FROM dbo.WorkItems WHERE ID={seed.TypedActivity}"));
        Assert.Equal(1, await db.Scalar<int>("SELECT COUNT(*) FROM dbo.TimeEntries WHERE EndWork IS NULL"));
    }

    [SqlServerFact]
    public async Task FailedSwitchLeavesTheRunningEntryActive()
    {
        await using var db = await IsolatedDatabase.Create();
        await using var ctx = db.Context();
        var seed = await SeedData(db, ctx);
        var handler = new TimeEntryCommandHandler(ctx, new TimeEntryServiceOptions(null!));
        var running = await handler.Handle(new StartWorkOnWorkItem(new Model.TimeEntry { WorkItemId = seed.PlainActivity }, seed.User), default);

        // An invalid destination step is rejected before anything is written.
        await Assert.ThrowsAnyAsync<Exception>(() => handler.Handle(new SwitchActiveWork(running,
            new Model.TimeEntry { WorkItemId = seed.TypedActivity, StartWork = DateTime.UtcNow, WorkflowStepId = 987654 }, seed.User), default));

        Assert.Null(await db.Scalar<DateTime?>($"SELECT EndWork FROM dbo.TimeEntries WHERE ID={running.Id}"));
        Assert.Equal(1, await db.Scalar<int>("SELECT COUNT(*) FROM dbo.TimeEntries"));

        // A failure while saving the new entry rolls the stop back too.
        await using var failing = db.Context(new SaveCounter { FailOnCall = 1 });
        var failingHandler = new TimeEntryCommandHandler(failing, new TimeEntryServiceOptions(null!));
        await Assert.ThrowsAnyAsync<Exception>(() => failingHandler.Handle(new SwitchActiveWork(running,
            new Model.TimeEntry { WorkItemId = seed.TypedActivity, StartWork = DateTime.UtcNow }, seed.User), default));

        Assert.Null(await db.Scalar<DateTime?>($"SELECT EndWork FROM dbo.TimeEntries WHERE ID={running.Id}"));
        Assert.Equal(1, await db.Scalar<int>("SELECT COUNT(*) FROM dbo.TimeEntries"));
    }

    [SqlServerFact]
    public async Task CompetingSwitchIsRejectedWhenTheRunningEntryWasAlreadyStoppedOrAnotherIsRunning()
    {
        await using var db = await IsolatedDatabase.Create();
        await using var ctx = db.Context();
        var seed = await SeedData(db, ctx);
        var handler = new TimeEntryCommandHandler(ctx, new TimeEntryServiceOptions(null!));
        var running = await handler.Handle(new StartWorkOnWorkItem(new Model.TimeEntry { WorkItemId = seed.PlainActivity }, seed.User), default);
        var next = new Model.TimeEntry { WorkItemId = seed.TypedActivity, StartWork = DateTime.UtcNow };

        // Another session already stopped the entry.
        await handler.Handle(new EndWorkOnWorkItem(new Model.TimeEntry { Id = running.Id }, seed.User.Username), default);
        await Assert.ThrowsAsync<SystemException>(() => handler.Handle(new SwitchActiveWork(running, next, seed.User), default));
        Assert.Equal(1, await db.Scalar<int>("SELECT COUNT(*) FROM dbo.TimeEntries"));

        // Another session started something else, so the entry being replaced is stale.
        var other = await handler.Handle(new StartWorkOnWorkItem(new Model.TimeEntry { WorkItemId = seed.PlainActivity }, seed.User), default);
        await db.Execute($"UPDATE dbo.TimeEntries SET EndWork=NULL WHERE ID={running.Id}");
        await Assert.ThrowsAsync<SystemException>(() => handler.Handle(new SwitchActiveWork(running, next, seed.User), default));

        Assert.Null(await db.Scalar<DateTime?>($"SELECT EndWork FROM dbo.TimeEntries WHERE ID={running.Id}"));
        Assert.Null(await db.Scalar<DateTime?>($"SELECT EndWork FROM dbo.TimeEntries WHERE ID={other.Id}"));
        Assert.Equal(2, await db.Scalar<int>("SELECT COUNT(*) FROM dbo.TimeEntries"));
    }

    [SqlServerFact]
    public async Task LoadedActivitiesCarryCategoryKindAndStepRoleSoTheMenuShowsItsItems()
    {
        await using var db = await IsolatedDatabase.Create();
        await using var ctx = db.Context();
        var seed = await SeedData(db, ctx);
        var kindTable = ctx.Model.FindEntityType(typeof(ActivityCategoryKind))!.GetTableName();
        var categoryTable = ctx.Model.FindEntityType(typeof(ActivityCategory))!.GetTableName();
        await db.Execute($"IF NOT EXISTS (SELECT 1 FROM dbo.{kindTable} WHERE Id=1) INSERT dbo.{kindTable}(Id,Name) VALUES(1,'Code')");
        await db.Execute($"INSERT dbo.{categoryTable}(Name,CategoryKindId,CreatedDate,CreatedBy,UpdatedDate,UpdatedBy) VALUES('Engineering',1,GETUTCDATE(),'t',GETUTCDATE(),'t')");
        var categoryId = await db.Scalar<int>($"SELECT Id FROM dbo.{categoryTable} WHERE Name='Engineering'");
        await db.Execute($"UPDATE dbo.WorkItemTypes SET CategoryId={categoryId} WHERE Name='Typed'");
        await db.Execute($"UPDATE dbo.WorkItems SET WorkflowStepId={seed.Steps[3]} WHERE ID={seed.TypedActivity}");
        await using var queryCtx = db.Context();

        var items = await new TimeKeeper.Domain.Queries.WorkItemQueryHandler(queryCtx).Handle(
            new TimeKeeper.Domain.Queries.GetFilteredWorkItems([w => w.Id == seed.TypedActivity]), default);

        var item = Assert.Single(items);
        var menu = new ActivityMenuService(new ActivityCapabilityPolicy())
            .GetVisibleItems(new TimeKeeper.Domain.Models.ActivityContext(item, false));
        Assert.Equal(["ResumeWork", "SubmitPr", "ViewNotes"], menu.Select(m => m.Key).ToArray());

        await new TimeEntryCommandHandler(ctx, new TimeEntryServiceOptions(null!)).Handle(new StartWorkOnWorkItem(new Model.TimeEntry { WorkItemId = seed.TypedActivity }, seed.User), default);
        var loaded = await new TimeKeeper.Domain.Queries.TimeEntryQueryHandler(db.Context()).Handle(
            new TimeKeeper.Domain.Queries.GetActiveTimeEntry(), default);
        Assert.Equal(1, loaded!.WorkItem!.Type!.CategoryKindId);
        Assert.Equal(Role.InProgress, loaded.WorkItem.WorkflowStep!.Role);
    }

    private static Model.TimeEntry Entry(int workItemId, int? stepId) => new()
    {
        WorkItemId = workItemId,
        StartWork = DateTime.UtcNow.AddHours(-1),
        EndWork = DateTime.UtcNow,
        Accomplishment = "Work",
        WorkflowStepId = stepId
    };

    private static async Task<Seed> SeedData(IsolatedDatabase db, TimeKeeperDbContext ctx)
    {
        await ctx.Database.EnsureCreatedAsync();
        var user = new Laborer { FirstName = "T", Email = "t@example.com", Username = "step-tests", Password = "x", CreatedBy = "t", UpdatedBy = "t" };
        ctx.Laborers.Add(user);
        await ctx.SaveChangesAsync();
        ctx.ChangeTracker.Clear();

        var workflow = new Model.Workflow
        {
            Name = "Delivery",
            Steps = new[] { "New", "Active", "Done", "Working", "Reviewing" }.Select(s => new Model.WorkflowStep
            {
                Name = s,
                Role = s == "Working" ? Role.InProgress : s == "Reviewing" ? Role.InReview : null
            }).ToList()
        };
        await new WorkflowCommandHandler(ctx).Handle(new SaveWorkflow(workflow, new Model.Laborer { Username = "step-tests" }), default);
        await db.Execute($"INSERT dbo.WorkItemTypes(Name,IsEnabled,WorkflowId) VALUES('Typed',1,{workflow.Id}); INSERT dbo.WorkItemTypes(Name,IsEnabled) VALUES('Plain',1); INSERT dbo.Projects(LongName,ShortName) VALUES('P','P')");
        var projectId = await db.Scalar<int>("SELECT ID FROM dbo.Projects");
        var typed = await db.Scalar<int>("SELECT Id FROM dbo.WorkItemTypes WHERE Name='Typed'");
        var plain = await db.Scalar<int>("SELECT Id FROM dbo.WorkItemTypes WHERE Name='Plain'");
        await db.Execute($"INSERT dbo.WorkItems(ProjectID,Title,WorkitemType,IsOpen,IsBillable,IsInReview,IsComplete,IsDeployed,ExcludeFromRollup) VALUES({projectId},'Typed',{typed},1,0,0,0,0,0),({projectId},'Plain',{plain},1,0,0,0,0,0)");
        var typedActivity = await db.Scalar<int>("SELECT ID FROM dbo.WorkItems WHERE Title='Typed'");
        var plainActivity = await db.Scalar<int>("SELECT ID FROM dbo.WorkItems WHERE Title='Plain'");
        var steps = workflow.Steps.OrderBy(s => s.SortOrder).Select(s => s.Id).ToArray();
        return new Seed(new Model.Laborer { Id = user.Id, Username = user.Username }, typedActivity, plainActivity, steps);
    }

    private sealed class SaveCounter : SaveChangesInterceptor
    {
        public int Calls { get; private set; }
        public int FailOnCall { get; set; }
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData data, InterceptionResult<int> result, CancellationToken ct = default)
        {
            Calls++;
            if (Calls == FailOnCall) throw new InvalidOperationException("Simulated write failure.");
            return ValueTask.FromResult(result);
        }
    }

    private sealed class IsolatedDatabase : IAsyncDisposable
    {
        private readonly string master, target, name;
        private IsolatedDatabase(string configuration)
        {
            name = "TimeKeeper_StepTests_" + Guid.NewGuid().ToString("N");
            var builder = new SqlConnectionStringBuilder(configuration) { InitialCatalog = "master" }; master = builder.ConnectionString;
            builder.InitialCatalog = name; target = builder.ConnectionString;
        }
        public static async Task<IsolatedDatabase> Create()
        {
            var db = new IsolatedDatabase(TestDatabaseConfiguration.TestConnectionString);
            await using var conn = new SqlConnection(db.master);
            await conn.OpenAsync();
            await using var cmd = new SqlCommand($"CREATE DATABASE [{db.name}]", conn);
            await cmd.ExecuteNonQueryAsync();
            return db;
        }
        public TimeKeeperDbContext Context(SaveCounter? counter = null) { var options = new DbContextOptionsBuilder<TimeKeeperDbContext>().UseSqlServer(target); if (counter != null) options.AddInterceptors(counter); return new(options.Options); }
        public async Task Execute(string sql) { await using var conn = new SqlConnection(target); await conn.OpenAsync(); await using var cmd = new SqlCommand(sql, conn); await cmd.ExecuteNonQueryAsync(); }
        public async Task<T> Scalar<T>(string sql) { await using var conn = new SqlConnection(target); await conn.OpenAsync(); await using var cmd = new SqlCommand(sql, conn); var value = await cmd.ExecuteScalarAsync(); return value == null || value is DBNull ? default! : (T)value; }
        public async ValueTask DisposeAsync() { SqlConnection.ClearAllPools(); await using var conn = new SqlConnection(master); await conn.OpenAsync(); await using var cmd = new SqlCommand($"ALTER DATABASE [{name}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{name}]", conn); await cmd.ExecuteNonQueryAsync(); }
    }
}

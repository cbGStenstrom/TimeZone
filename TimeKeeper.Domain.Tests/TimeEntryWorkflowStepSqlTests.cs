using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using TimeKeeper.DataAccess.Entities;
using TimeKeeper.Domain.Commands;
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
    public async Task MovingToInReviewStepSetsIsInReviewAndAnyOtherStepClearsIt()
    {
        await using var db = await IsolatedDatabase.Create();
        await using var ctx = db.Context();
        var seed = await SeedData(db, ctx);
        var handler = new TimeEntryCommandHandler(ctx, new TimeEntryServiceOptions(null!));

        await handler.Handle(new CreateTimeEntry(Entry(seed.TypedActivity, seed.Steps[4]), seed.User), default);
        Assert.Equal(1, await db.Scalar<int>($"SELECT CAST(IsInReview AS int) FROM dbo.WorkItems WHERE ID={seed.TypedActivity}"));

        await handler.Handle(new CreateTimeEntry(Entry(seed.TypedActivity, seed.Steps[3]), seed.User), default);
        Assert.Equal(0, await db.Scalar<int>($"SELECT CAST(IsInReview AS int) FROM dbo.WorkItems WHERE ID={seed.TypedActivity}"));
    }

    [SqlServerFact]
    public async Task SetReviewStateMovesToReviewAndProgressStepsWithHistory()
    {
        await using var db = await IsolatedDatabase.Create();
        await using var ctx = db.Context();
        var seed = await SeedData(db, ctx);
        var handler = new WorkItemCommandHandler(ctx);

        Assert.True(await handler.Handle(new SetWorkItemReviewState(seed.TypedActivity, true, "tester"), default));
        Assert.Equal(seed.Steps[4], await db.Scalar<int?>($"SELECT WorkflowStepId FROM dbo.WorkItems WHERE ID={seed.TypedActivity}"));
        Assert.Equal(1, await db.Scalar<int>($"SELECT CAST(IsInReview AS int) FROM dbo.WorkItems WHERE ID={seed.TypedActivity}"));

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
        Assert.Equal(0, await db.Scalar<int>("SELECT COUNT(*) FROM dbo.WorkItemWorkflowStepHistory"));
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
            Steps = new[] { "New", "Active", "Done", "In Progress", "In Review" }.Select(s => new Model.WorkflowStep { Name = s }).ToList()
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

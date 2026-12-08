using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using TimeKeeper.DataAccess.Entities;
using TimeKeeper.Domain.Queries;
using TimeKeeper.Domain.Utilities;
using Xunit;

namespace TimeKeeper.Domain.Tests;

public class DashboardInsightSqlTests
{
    [SqlServerFact]
    public async Task TimeSlicesCountOnlyAtWorkEntriesBucketedByStartDayAndOpenEntriesElapsed()
    {
        await using var database = await IsolatedDatabase.Create();
        await using var context = database.Context();
        await context.Database.EnsureCreatedAsync();

        var type = new WorkItemType { Name = "Feature", IsEnabled = true };
        var project = new Project { Key = "JCAM", LongName = "P", ShortName = "P" };
        var laborer = new Laborer { FirstName = "F", Email = "f@example.invalid", Username = "dash", Password = "synthetic" };
        var work = new WorkItem { Project = project, Type = type, ActivityNumber = "0001", Title = "Work", IsOpen = true, ExcludeFromRollup = false };
        var away = new WorkItem { Project = project, Type = type, ActivityNumber = "0002", Title = "Away", IsOpen = true, ExcludeFromRollup = true };
        context.WorkItems.AddRange(work, away);
        context.Laborers.Add(laborer);
        await context.SaveChangesAsync();

        var day = new DateTime(2026, 10, 12, 0, 0, 0, DateTimeKind.Local).ConvertLocalToUtc();
        context.TimeEntries.AddRange(
            new TimeEntry { WorkItem = work, Laborer = laborer, StartWork = day.AddHours(9), EndWork = day.AddHours(10) },
            new TimeEntry { WorkItem = work, Laborer = laborer, StartWork = day.AddHours(23), EndWork = day.AddHours(25) },
            new TimeEntry { WorkItem = away, Laborer = laborer, StartWork = day.AddHours(11), EndWork = day.AddHours(19) },
            new TimeEntry { WorkItem = work, Laborer = laborer, StartWork = day.AddDays(2), EndWork = day.AddDays(2).AddHours(1) });
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var handler = new DashboardInsightQueryHandler(context);
        var slices = await handler.Handle(new GetDashboardTimeSlices(new DateOnly(2026, 10, 12), new DateOnly(2026, 10, 13)), default);

        Assert.All(slices, s => Assert.Equal("JCAM-0001 Work", s.Name));
        Assert.Equal([60, 120], slices.OrderBy(s => s.Minutes).Select(s => s.Minutes));
        Assert.All(slices, s => Assert.Equal(new DateOnly(2026, 10, 12), s.Date));
    }

    [SqlServerFact]
    public async Task StepMovementCountsDistinctActivitiesWhoseLatestChangeIsInRangeOnTheStepOfTheirOwnWorkflow()
    {
        await using var database = await IsolatedDatabase.Create();
        await using var context = database.Context();
        await context.Database.EnsureCreatedAsync();

        var flow = new Workflow { Name = "Dev", IsEnabled = true };
        var inProgress = new WorkflowStep { Workflow = flow, Name = "In Progress", SortOrder = 1 };
        var inReview = new WorkflowStep { Workflow = flow, Name = "In Review", SortOrder = 2 };
        var otherFlow = new Workflow { Name = "Other", IsEnabled = true };
        var foreignReview = new WorkflowStep { Workflow = otherFlow, Name = "In Review", SortOrder = 1 };
        var feature = new WorkItemType { Name = "Feature", IsEnabled = true, Workflow = flow };
        var bug = new WorkItemType { Name = "Bugfix", IsEnabled = true, Workflow = flow };
        var project = new Project { Key = "JCAM", LongName = "P", ShortName = "P" };
        WorkItem Item(WorkItemType t, string n) => new() { Project = project, Type = t, ActivityNumber = n, Title = n, IsOpen = true };
        var movedTwice = Item(feature, "1");
        var movedOnce = Item(feature, "2");
        var movedOut = Item(feature, "3");
        var oldMove = Item(feature, "4");
        var wrongType = Item(bug, "5");
        context.WorkItems.AddRange(movedTwice, movedOnce, movedOut, oldMove, wrongType);
        context.WorkflowSteps.AddRange(inProgress, inReview, foreignReview);
        await context.SaveChangesAsync();

        var inRange = new DateTime(2026, 10, 12, 12, 0, 0, DateTimeKind.Utc);
        WorkItemWorkflowStepHistory Move(WorkItem i, WorkflowStep s, DateTime at) =>
            new() { WorkItemId = i.Id, ToWorkflowStepId = s.Id, ChangedUtc = at, ChangedBy = "t" };
        context.WorkItemWorkflowStepHistory.AddRange(
            Move(movedTwice, inProgress, inRange), Move(movedTwice, inReview, inRange.AddHours(1)),
            Move(movedOnce, inReview, inRange),
            Move(movedOut, inReview, inRange), Move(movedOut, inProgress, inRange.AddHours(2)),
            Move(oldMove, inReview, inRange.AddDays(-30)),
            Move(wrongType, inReview, inRange));
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var handler = new DashboardInsightQueryHandler(context);
        var start = new DateOnly(2026, 10, 11);
        var end = new DateOnly(2026, 10, 13);

        Assert.Equal(2, await handler.Handle(new GetStepMovementCount(start, end, "Feature", "In Review"), default));
        Assert.Equal(1, await handler.Handle(new GetStepMovementCount(start, end, "Feature", "In Progress"), default));
        Assert.Equal(1, await handler.Handle(new GetStepMovementCount(start, end, "Bugfix", "In Review"), default));
        Assert.Equal(0, await handler.Handle(new GetStepMovementCount(start, end, "Bugfix", "In Progress"), default));
    }

    private sealed class IsolatedDatabase : IAsyncDisposable
    {
        private string Master { get; }
        private string Name { get; } = "TimeKeeper_DashTests_" + Guid.NewGuid().ToString("N");
        private string Target { get; }

        private IsolatedDatabase()
        {
            var builder = new SqlConnectionStringBuilder(TestDatabaseConfiguration.TestConnectionString)
            {
                InitialCatalog = "master"
            };
            this.Master = builder.ConnectionString;
            builder.InitialCatalog = this.Name;
            this.Target = builder.ConnectionString;
        }

        public static async Task<IsolatedDatabase> Create()
        {
            var database = new IsolatedDatabase();
            await using var connection = new SqlConnection(database.Master);
            await connection.OpenAsync();
            await using var command = new SqlCommand($"CREATE DATABASE [{database.Name}]", connection);
            await command.ExecuteNonQueryAsync();
            return database;
        }

        public TimeKeeperDbContext Context() =>
            new(new DbContextOptionsBuilder<TimeKeeperDbContext>().UseSqlServer(this.Target).Options);

        public async ValueTask DisposeAsync()
        {
            SqlConnection.ClearAllPools();
            await using var connection = new SqlConnection(this.Master);
            await connection.OpenAsync();
            await using var command = new SqlCommand(
                $"ALTER DATABASE [{this.Name}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{this.Name}]",
                connection);
            await command.ExecuteNonQueryAsync();
        }
    }
}

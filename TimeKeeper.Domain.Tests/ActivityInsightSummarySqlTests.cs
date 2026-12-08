using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using TimeKeeper.DataAccess.Entities;
using TimeKeeper.Domain.Queries;
using TimeKeeper.Domain.Utilities;
using Xunit;

namespace TimeKeeper.Domain.Tests;

public class ActivityInsightSummarySqlTests
{
    [SqlServerFact]
    public async Task SummaryAggregatesPreciseMinutesExcludesTimeAwayAndCapsLists()
    {
        await using var database = await IsolatedDatabase.Create();
        await using var context = database.Context();
        await context.Database.EnsureCreatedAsync();

        var work = new WorkItemType { Name = "Feature", IsEnabled = true };
        var pto = new WorkItemType { Name = "PTO", IsEnabled = true };
        var project = new Project { Key = "JCAM", LongName = "P", ShortName = "P" };
        var laborer = new Laborer
        {
            FirstName = "Fixture", Email = "fixture@example.invalid", Username = "insight-fixture", Password = "synthetic"
        };
        var billable = new WorkItem { Project = project, Type = work, ActivityNumber = "0001", Title = "Big", IsBillable = true, IsOpen = true };
        var nonBillable = new WorkItem { Project = project, Type = work, ActivityNumber = "0002", Title = "Small", IsBillable = false, IsOpen = true };
        var leave = new WorkItem { Project = project, Type = pto, ActivityNumber = "0003", Title = "Vacation", IsBillable = false, IsOpen = true };
        context.WorkItems.AddRange(billable, nonBillable, leave);
        context.Laborers.Add(laborer);
        await context.SaveChangesAsync();
        // IsBillable has a database default; set explicitly.
        billable.IsBillable = true;
        nonBillable.IsBillable = false;
        await context.SaveChangesAsync();

        var day = new DateTime(2026, 10, 12, 0, 0, 0, DateTimeKind.Local);
        var utc = day.ConvertLocalToUtc();
        context.TimeEntries.AddRange(
            Entry(billable, utc.AddHours(9), 47, "Wrote code"),
            Entry(nonBillable, utc.AddHours(11), 13, "Tidied"),
            Entry(leave, utc.AddDays(1).AddHours(9), 480, "Away"),
            new TimeEntry { WorkItem = billable, Laborer = laborer, StartWork = utc.AddHours(14), EndWork = null });
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var handler = new ActivityInsightQueryHandler(context);
        var summary = await handler.Handle(new GetActivityInsightSummary(
            day, day.AddDays(2).AddTicks(-1), 1, 1, true, ["PTO"]), default);

        Assert.Equal(4, summary.EntryCount);
        Assert.Equal(1, summary.OpenEntryCount);
        Assert.Equal(47 + 13 + 480, summary.TotalMinutes);
        Assert.Equal(47, summary.BillableMinutes);
        Assert.Equal(13, summary.NonBillableMinutes);
        Assert.Equal(480, summary.NonWorkMinutes);
        Assert.Equal(1, summary.ActiveDayCount);
        Assert.Equal(2, summary.DailyTotals.Count);
        Assert.Equal(0, summary.DailyTotals[1].WorkMinutes);
        var item = Assert.Single(summary.TopWorkItems);
        Assert.Equal(("JCAM", "0001", 47), (item.ProjectKey, item.ActivityNumber, item.Minutes));
        Assert.Equal(60, Assert.Single(summary.ProjectTotals).Minutes);
        Assert.Single(summary.Accomplishments);

        var noText = await handler.Handle(new GetActivityInsightSummary(day, day.AddDays(1), 5, 5, false, ["PTO"]), default);
        Assert.Empty(noText.Accomplishments);

        TimeEntry Entry(WorkItem item, DateTime start, int minutes, string text) => new()
        {
            WorkItem = item, Laborer = laborer, StartWork = start, EndWork = start.AddMinutes(minutes), Accomplishment = text
        };
    }

    // The existing fixtures are private to their test classes; keep this one local and disposable.
    private sealed class IsolatedDatabase : IAsyncDisposable
    {
        private string Master { get; }
        private string Name { get; } = "TimeKeeper_InsightTests_" + Guid.NewGuid().ToString("N");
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

using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using TimeKeeper.DataAccess.Entities;
using TimeKeeper.Domain.Commands;
using Model = TimeKeeper.Domain.Models;
using TimeKeeper.Domain.Queries;
using Xunit;
namespace TimeKeeper.Domain.Tests;

public class ActivityCategoryTests
{
    private static readonly Model.Laborer User = new() { Username = "category-tests" };

    [Fact]
    public void ValidateTrimsAndRejectsBlankOrTooLongNames()
    {
        var ok = new Model.ActivityCategory { Name = "  Billable ", KindId = 1 };
        ok.Validate();
        Assert.Equal("Billable", ok.Name);

        Assert.Throws<InvalidOperationException>(() => new Model.ActivityCategory { Name = "   ", KindId = 1 }.Validate());
        Assert.Throws<InvalidOperationException>(() => new Model.ActivityCategory { Name = new string('x', 121), KindId = 1 }.Validate());
    }

    [Fact]
    public void IsInUseWhenTypesOrActivitiesExist()
    {
        Assert.False(new Model.ActivityCategory().IsInUse);
        Assert.True(new Model.ActivityCategory { ActivityTypeCount = 1 }.IsInUse);
        Assert.True(new Model.ActivityCategory { ActivityCount = 1 }.IsInUse);
    }

    [SqlServerFact]
    public async Task CategoriesAreUniqueCountedAssignableAndProtectedWhenInUse()
    {
        await using var db = await IsolatedDatabase.Create();
        await using var ctx = db.Context();
        await ctx.Database.EnsureCreatedAsync();
        var categories = new ActivityCategoryCommandHandler(ctx);
        var types = new WorkItemTypeCommandHandler(ctx);

        var billable = new Model.ActivityCategory { Name = "Billable", KindId = 1 };
        Assert.True(await categories.Handle(new SaveActivityCategory(billable, User), default));
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            categories.Handle(new SaveActivityCategory(new Model.ActivityCategory { Name = "BILLABLE", KindId = 1 }, User), default));
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            categories.Handle(new SaveActivityCategory(new Model.ActivityCategory { Name = " ", KindId = 1 }, User), default));

        var type = new Model.WorkItemType { Name = "Bug", CategoryId = billable.Id };
        await types.Handle(new SaveWorkItemType(type, User), default);

        var row = Assert.Single(await new ActivityCategoryQueryHandler(ctx).Handle(new GetActivityCategories(), default));
        Assert.Equal(1, row.ActivityTypeCount);
        Assert.True(row.IsInUse);
        var listed = Assert.Single(await new WorkItemTypeQueryHandler(ctx).Handle(new(), default));
        Assert.Equal("Billable", listed.CategoryName);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            categories.Handle(new SaveActivityCategory(new Model.ActivityCategory { Name = "NoKind" }, User), default));
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            categories.Handle(new SaveActivityCategory(new Model.ActivityCategory { Name = "BadKind", KindId = 99 }, User), default));

        var kinds = await new ActivityCategoryQueryHandler(ctx).Handle(new GetActivityCategoryKinds(), default);
        Assert.Equal(["Code", "Meeting", "TimeOff", "Other"], kinds.Select(k => k.Name));

        var edit = row.Draft();
        edit.KindId = 2;
        Assert.True(await categories.Handle(new SaveActivityCategory(edit, User), default));
        Assert.Equal("Meeting", Assert.Single(await new ActivityCategoryQueryHandler(ctx).Handle(new GetActivityCategories(), default)).KindName);

        await Assert.ThrowsAsync<InvalidOperationException>(() => categories.Handle(new DeleteActivityCategory(billable.Id), default));

        type.CategoryId = null;
        await types.Handle(new SaveWorkItemType(type, User), default);
        Assert.True(await categories.Handle(new DeleteActivityCategory(billable.Id), default));
    }

    private sealed class IsolatedDatabase : IAsyncDisposable
    {
        private readonly string master, target, name;

        private IsolatedDatabase(string configuration)
        {
            name = "TimeKeeper_CategoryTests_" + Guid.NewGuid().ToString("N");
            var builder = new SqlConnectionStringBuilder(configuration) { InitialCatalog = "master" };
            master = builder.ConnectionString;
            builder.InitialCatalog = name;
            target = builder.ConnectionString;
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

        public TimeKeeperDbContext Context() => new(new DbContextOptionsBuilder<TimeKeeperDbContext>().UseSqlServer(target).Options);

        public async ValueTask DisposeAsync()
        {
            SqlConnection.ClearAllPools();
            await using var conn = new SqlConnection(master);
            await conn.OpenAsync();
            await using var cmd = new SqlCommand($"ALTER DATABASE [{name}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{name}]", conn);
            await cmd.ExecuteNonQueryAsync();
        }
    }
}

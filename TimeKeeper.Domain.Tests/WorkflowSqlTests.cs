using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using TimeKeeper.DataAccess.Entities;
using TimeKeeper.Domain.Commands;
using TimeKeeper.Domain.Queries;
using Xunit;

using Model = TimeKeeper.Domain.Models;
using StepRole = TimeKeeper.Domain.Enums.WorkflowStepRole;
namespace TimeKeeper.Domain.Tests;

// Each test creates and removes only its own GUID-named database on the configured test server.
public class WorkflowSqlTests
{
    private static readonly Model.Laborer User = new() { Username = "workflow-tests" };

    private static Model.Workflow NewWorkflow(string name, params string[] steps) => new()
    {
        Name = name,
        Steps = steps.Select(s => new Model.WorkflowStep { Name = s }).ToList()
    };

    private static async Task<int> AddActivity(IsolatedDatabase db, int projectId, int typeId, string title, bool isOpen = true, bool inReview = false)
    {
        await db.Execute($"INSERT dbo.WorkItems(ProjectID,Title,WorkitemType,IsOpen,IsBillable,IsInReview,IsComplete,IsDeployed,ExcludeFromRollup) VALUES({projectId},'{title}',{typeId},{(isOpen ? 1 : 0)},0,{(inReview ? 1 : 0)},0,0,0)");
        return await db.Scalar<int>($"SELECT ID FROM dbo.WorkItems WHERE Title='{title}'");
    }

    [SqlServerFact]
    public async Task WorkflowCrudUniquenessReorderAndDeleteRules()
    {
        await using var db = await IsolatedDatabase.Create();
        await using var ctx = db.Context();
        await ctx.Database.EnsureCreatedAsync();
        var handler = new WorkflowCommandHandler(ctx);
        var query = new WorkflowQueryHandler(ctx);

        var workflow = NewWorkflow("Delivery", "New", "Active", "Done");
        workflow.Steps[1].Role = StepRole.InReview;
        workflow.Steps[2].Role = StepRole.Done;
        Assert.True(await handler.Handle(new SaveWorkflow(workflow, User), default));
        Assert.False(workflow.IsNew);
        Assert.Equal([1, 2, 3], workflow.Steps.Select(s => s.SortOrder));
        Assert.All(workflow.Steps, s => Assert.True(s.Id > 0));
        Assert.Equal(StepRole.InReview, workflow.Steps[1].Role);
        Assert.Equal(StepRole.Done, workflow.Steps[2].Role);

        await Assert.ThrowsAsync<InvalidOperationException>(() => handler.Handle(new SaveWorkflow(NewWorkflow("DELIVERY", "A"), User), default));
        await Assert.ThrowsAsync<InvalidOperationException>(() => handler.Handle(new SaveWorkflow(NewWorkflow("Other"), User), default));

        // Reorder (reverse), rename and add a step in one save.
        var ids = workflow.Steps.Select(s => s.Id).ToList();
        workflow.Steps.Reverse();
        workflow.Steps[0].Name = "Finished";
        workflow.Steps.Add(new Model.WorkflowStep { Name = "Archived" });
        await handler.Handle(new SaveWorkflow(workflow, User), default);
        var saved = (await query.Handle(new GetWorkflows(), default)).Single();
        Assert.Equal(["Finished", "Active", "New", "Archived"], saved.Steps.Select(s => s.Name));
        Assert.Equal([1, 2, 3, 4], saved.Steps.Select(s => s.SortOrder));
        Assert.Equal(ids.Reverse<int>(), saved.Steps.Take(3).Select(s => s.Id));
        Assert.Equal(StepRole.Done, saved.Steps[0].Role);
        Assert.Equal(StepRole.InReview, saved.Steps[1].Role);

        // Disable / enable filtering.
        Assert.True(await handler.Handle(new SetWorkflowEnabled(saved.Id, false, User), default));
        Assert.False(await handler.Handle(new SetWorkflowEnabled(saved.Id, false, User), default));
        Assert.Empty(await query.Handle(new GetWorkflows(true), default));
        await handler.Handle(new SetWorkflowEnabled(saved.Id, true, User), default);

        // A step in use cannot be removed; an unused one can, and history references are released.
        await db.Execute($"INSERT dbo.WorkItemTypes(Name,IsEnabled,WorkflowId) VALUES('Typed',1,{saved.Id}); INSERT dbo.Projects(LongName,ShortName) VALUES('P','P')");
        var typeId = await db.Scalar<int>("SELECT Id FROM dbo.WorkItemTypes");
        var projectId = await db.Scalar<int>("SELECT ID FROM dbo.Projects");
        var activityId = await AddActivity(db, projectId, typeId, "In use");
        var inUse = saved.Steps[1];
        await db.Execute($"UPDATE dbo.WorkItems SET WorkflowStepId={inUse.Id} WHERE ID={activityId}");
        var unused = saved.Steps[3];
        await db.Execute($"INSERT dbo.WorkItemWorkflowStepHistory(WorkItemId,FromWorkflowStepId,ToWorkflowStepId) VALUES({activityId},{unused.Id},{inUse.Id})");

        saved.Steps.Remove(inUse);
        await Assert.ThrowsAsync<InvalidOperationException>(() => handler.Handle(new SaveWorkflow(saved, User), default));
        saved.Steps.Insert(1, inUse);
        saved.Steps.Remove(unused);
        await handler.Handle(new SaveWorkflow(saved, User), default);
        Assert.Equal(3, await db.Scalar<int>("SELECT COUNT(*) FROM dbo.WorkflowSteps"));
        Assert.Equal(1, await db.Scalar<int>("SELECT COUNT(*) FROM dbo.WorkItemWorkflowStepHistory WHERE FromWorkflowStepId IS NULL"));

        // A workflow used by a type cannot be deleted; an unused one cascades its steps.
        await Assert.ThrowsAsync<InvalidOperationException>(() => handler.Handle(new DeleteWorkflow(saved.Id), default));
        await db.Execute("UPDATE dbo.WorkItems SET WorkflowStepId=NULL; UPDATE dbo.WorkItemTypes SET WorkflowId=NULL");
        Assert.True(await handler.Handle(new DeleteWorkflow(saved.Id), default));
        Assert.False(await handler.Handle(new DeleteWorkflow(saved.Id), default));
        Assert.Equal(0, await db.Scalar<int>("SELECT COUNT(*) FROM dbo.WorkflowSteps"));
    }

    [SqlServerFact]
    public async Task ChangingTypeWorkflowMapsActivitiesAndWritesHistory()
    {
        await using var db = await IsolatedDatabase.Create();
        await using var ctx = db.Context();
        await ctx.Database.EnsureCreatedAsync();
        var workflows = new WorkflowCommandHandler(ctx);
        var types = new WorkItemTypeCommandHandler(ctx);
        var first = NewWorkflow("First", "To Do", "In Review", "Done");
        var second = NewWorkflow("Second", "Backlog", "Complete");
        await workflows.Handle(new SaveWorkflow(first, User), default);
        await workflows.Handle(new SaveWorkflow(second, User), default);
        var disabled = NewWorkflow("Disabled", "Only");
        disabled.IsEnabled = false;
        await workflows.Handle(new SaveWorkflow(disabled, User), default);

        var type = new Model.WorkItemType { Name = "Story" };
        await types.Handle(new SaveWorkItemType(type, User), default);
        await db.Execute("INSERT dbo.Projects(LongName,ShortName) VALUES('P','P')");
        var projectId = await db.Scalar<int>("SELECT ID FROM dbo.Projects");
        var open = await AddActivity(db, projectId, type.Id, "open");
        var review = await AddActivity(db, projectId, type.Id, "review", inReview: true);
        var closed = await AddActivity(db, projectId, type.Id, "closed", isOpen: false);
        async Task<int?> Step(int id) => await db.Scalar<int?>($"SELECT WorkflowStepId FROM dbo.WorkItems WHERE ID={id}");

        // Disabled workflows cannot be newly assigned.
        type.WorkflowId = disabled.Id;
        await Assert.ThrowsAsync<InvalidOperationException>(() => types.Handle(new SaveWorkItemType(type, User), default));

        type.WorkflowId = first.Id;
        Assert.True(await types.Handle(new SaveWorkItemType(type, User), default));
        Assert.Equal(first.Steps[0].Id, await Step(open));
        Assert.Equal(first.Steps[1].Id, await Step(review));
        Assert.Equal(first.Steps[2].Id, await Step(closed));
        Assert.Equal(3, await db.Scalar<int>("SELECT COUNT(*) FROM dbo.WorkItemWorkflowStepHistory WHERE FromWorkflowStepId IS NULL AND ToWorkflowStepId IS NOT NULL"));
        Assert.Equal("First", (await new WorkItemTypeQueryHandler(ctx).Handle(new GetWorkItemTypes(), default)).Single().WorkflowName);

        // Switching to a different workflow remaps every activity.
        type.WorkflowId = second.Id;
        await types.Handle(new SaveWorkItemType(type, User), default);
        Assert.Equal(second.Steps[0].Id, await Step(open));
        Assert.Equal(second.Steps[0].Id, await Step(review));
        Assert.Equal(second.Steps[1].Id, await Step(closed));
        Assert.Equal(6, await db.Scalar<int>("SELECT COUNT(*) FROM dbo.WorkItemWorkflowStepHistory"));

        // Removing the workflow clears steps and records the change.
        type.WorkflowId = null;
        await types.Handle(new SaveWorkItemType(type, User), default);
        Assert.Null(await Step(open));
        Assert.Null(await Step(closed));
        Assert.Equal(3, await db.Scalar<int>("SELECT COUNT(*) FROM dbo.WorkItemWorkflowStepHistory WHERE ToWorkflowStepId IS NULL"));
    }

    [SqlServerFact]
    public async Task BulkWorkflowChangeRequiresOneChosenReviewStepForAllReviewActivities()
    {
        await using var db = await IsolatedDatabase.Create();
        await using var ctx = db.Context();
        await ctx.Database.EnsureCreatedAsync();
        var workflows = new WorkflowCommandHandler(ctx);
        var types = new WorkItemTypeCommandHandler(ctx);
        var source = NewWorkflow("Source", "Current");
        var target = NewWorkflow("Target", "Peer Check", "Quality Check", "Security Review", "Done");
        target.Steps[0].Role = StepRole.InReview;
        target.Steps[1].Role = StepRole.InReview;
        target.Steps[2].Role = StepRole.InReview;
        await workflows.Handle(new SaveWorkflow(source, User), default);
        await workflows.Handle(new SaveWorkflow(target, User), default);

        var type = new Model.WorkItemType { Name = "Story", WorkflowId = source.Id };
        await types.Handle(new SaveWorkItemType(type, User), default);
        await db.Execute("INSERT dbo.Projects(LongName,ShortName) VALUES('P','P')");
        var projectId = await db.Scalar<int>("SELECT ID FROM dbo.Projects");
        var reviewOne = await AddActivity(db, projectId, type.Id, "review-one", inReview: true);
        var reviewTwo = await AddActivity(db, projectId, type.Id, "review-two", inReview: true);
        var ordinary = await AddActivity(db, projectId, type.Id, "ordinary");

        type.WorkflowId = target.Id;
        await Assert.ThrowsAsync<InvalidOperationException>(() => types.Handle(new SaveWorkItemType(type, User), default));
        Assert.Equal(source.Id, await db.Scalar<int>($"SELECT WorkflowId FROM dbo.WorkItemTypes WHERE Id={type.Id}"));
        Assert.Null(await db.Scalar<int?>($"SELECT WorkflowStepId FROM dbo.WorkItems WHERE Id={reviewOne}"));
        Assert.Null(await db.Scalar<int?>($"SELECT WorkflowStepId FROM dbo.WorkItems WHERE Id={reviewTwo}"));
        Assert.Null(await db.Scalar<int?>($"SELECT WorkflowStepId FROM dbo.WorkItems WHERE Id={ordinary}"));

        await types.Handle(new SaveWorkItemType(type, User, target.Steps[2].Id), default);
        Assert.Equal(target.Steps[2].Id, await db.Scalar<int?>($"SELECT WorkflowStepId FROM dbo.WorkItems WHERE Id={reviewOne}"));
        Assert.Equal(target.Steps[2].Id, await db.Scalar<int?>($"SELECT WorkflowStepId FROM dbo.WorkItems WHERE Id={reviewTwo}"));
        Assert.Equal(target.Steps[0].Id, await db.Scalar<int?>($"SELECT WorkflowStepId FROM dbo.WorkItems WHERE Id={ordinary}"));
    }

    [SqlServerFact]
    public async Task ActivityStepRulesOnAddAndUpdate()
    {
        await using var db = await IsolatedDatabase.Create();
        await using var ctx = db.Context();
        await ctx.Database.EnsureCreatedAsync();
        var workflows = new WorkflowCommandHandler(ctx);
        var types = new WorkItemTypeCommandHandler(ctx);
        var items = new WorkItemCommandHandler(ctx);
        var flow = NewWorkflow("Flow", "New", "Doing", "Done");
        var other = NewWorkflow("Other", "Elsewhere");
        await workflows.Handle(new SaveWorkflow(flow, User), default);
        await workflows.Handle(new SaveWorkflow(other, User), default);
        var withFlow = new Model.WorkItemType { Name = "With flow", WorkflowId = flow.Id };
        var plain = new Model.WorkItemType { Name = "Plain" };
        await types.Handle(new SaveWorkItemType(withFlow, User), default);
        await types.Handle(new SaveWorkItemType(plain, User), default);
        var project = new Project { LongName = "P", ShortName = "P" };
        ctx.Projects.Add(project);
        await ctx.SaveChangesAsync();

        Model.WorkItem Item(int typeId, int? step = null) => new() { ProjectId = project.Id, Title = "Item" + Guid.NewGuid().ToString("N"), WorkItemType = typeId, WorkflowStepId = step, IsOpen = true };

        // Missing step defaults to the first step; a foreign step or a step without workflow is rejected.
        var added = await items.Handle(new AddWorkItem(Item(withFlow.Id)), default);
        Assert.Equal(flow.Steps[0].Id, added.WorkflowStepId);
        Assert.Equal("New", added.WorkflowStep!.Name);
        await Assert.ThrowsAsync<InvalidOperationException>(() => items.Handle(new AddWorkItem(Item(withFlow.Id, other.Steps[0].Id)), default));
        await Assert.ThrowsAsync<InvalidOperationException>(() => items.Handle(new AddWorkItem(Item(plain.Id, flow.Steps[0].Id)), default));
        var noFlow = await items.Handle(new AddWorkItem(Item(plain.Id)), default);
        Assert.Null(noFlow.WorkflowStepId);

        // Steps move freely and each move writes history.
        added.WorkflowStepId = flow.Steps[2].Id;
        Assert.True(await items.Handle(new UpdateWorkItem(added), default));
        added.WorkflowStepId = flow.Steps[0].Id;
        await items.Handle(new UpdateWorkItem(added), default);
        Assert.Equal(3, await db.Scalar<int>($"SELECT COUNT(*) FROM dbo.WorkItemWorkflowStepHistory WHERE WorkItemId={added.Id}"));
        added.WorkflowStepId = other.Steps[0].Id;
        await Assert.ThrowsAsync<InvalidOperationException>(() => items.Handle(new UpdateWorkItem(added), default));

        // Changing type to one without a workflow clears the step; back again maps by status.
        added.WorkflowStepId = flow.Steps[0].Id;
        added.WorkItemType = plain.Id;
        await items.Handle(new UpdateWorkItem(added), default);
        Assert.Null(added.WorkflowStepId);
        added.WorkItemType = withFlow.Id;
        added.IsOpen = false;
        await items.Handle(new UpdateWorkItem(added), default);
        Assert.Equal(flow.Steps[2].Id, added.WorkflowStepId);
    }

    [SqlServerFact]
    public async Task SqlProjectTablesEnforceConstraints()
    {
        await using var db = await IsolatedDatabase.Create();
        foreach (var table in new[] { "WorkflowStepRoles", "Workflows", "WorkflowSteps", "ActivityCategoryKinds", "ActivityCategories", "WorkItemTypes", "Projects", "Laborers", "WorkItems", "TimeEntries", "WorkItemWorkflowStepHistory" })
        {
            var script = File.ReadAllText(Path.Combine(RepositoryRoot(), "TimeKeeper.Data", "Tables", table + ".sql"));
            foreach (var batch in System.Text.RegularExpressions.Regex.Split(script, @"^\s*GO\s*$", System.Text.RegularExpressions.RegexOptions.Multiline))
            {
                if (!string.IsNullOrWhiteSpace(batch)) await db.Execute(batch);
            }
        }

        await db.Execute("INSERT dbo.Workflows(Name,IsEnabled) VALUES('Flow',1); INSERT dbo.WorkflowSteps(WorkflowId,Name,SortOrder) VALUES(1,'A',1),(1,'B',2)");
        await Assert.ThrowsAsync<SqlException>(() => db.Execute("INSERT dbo.Workflows(Name,IsEnabled) VALUES('flow',1)"));
        await Assert.ThrowsAsync<SqlException>(() => db.Execute("INSERT dbo.Workflows(Name,IsEnabled) VALUES('  ',1)"));
        await Assert.ThrowsAsync<SqlException>(() => db.Execute("INSERT dbo.WorkflowSteps(WorkflowId,Name,SortOrder) VALUES(1,'a',3)"));
        await Assert.ThrowsAsync<SqlException>(() => db.Execute("INSERT dbo.WorkflowSteps(WorkflowId,Name,SortOrder) VALUES(1,'C',2)"));

        await db.Execute("INSERT dbo.WorkItemTypes(Name,IsEnabled,WorkflowId) VALUES('T',1,1)");
        await Assert.ThrowsAsync<SqlException>(() => db.Execute("DELETE dbo.Workflows"));
        await db.Execute("UPDATE dbo.WorkItemTypes SET WorkflowId=NULL; DELETE dbo.Workflows");
        Assert.Equal(0, await db.Scalar<int>("SELECT COUNT(*) FROM dbo.WorkflowSteps"));
    }

    [SqlServerFact]
    public async Task WorkflowStepRoleMigrationIsIdempotentAndLeavesExistingStepsUnassigned()
    {
        await using var db = await IsolatedDatabase.Create();
        await db.Execute("""
            CREATE TABLE dbo.WorkflowSteps
            (
                Id INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_WorkflowSteps PRIMARY KEY,
                WorkflowId INT NOT NULL,
                Name NVARCHAR(120) NOT NULL,
                SortOrder INT NOT NULL
            );
            INSERT dbo.WorkflowSteps(WorkflowId, Name, SortOrder) VALUES(1, 'In Review', 1);
            """);

        var scriptPath = Path.Combine(RepositoryRoot(), "TimeKeeper.Data", "Scripts", "032-WorkflowStepRoles.sql");
        var script = await File.ReadAllTextAsync(scriptPath);
        await db.Execute(script);

        Assert.Equal(6, await db.Scalar<int>("SELECT COUNT(*) FROM dbo.WorkflowStepRoles"));
        Assert.Equal("Cancelled", await db.Scalar<string>("SELECT Name FROM dbo.WorkflowStepRoles WHERE Id=6"));
        Assert.Null(await db.Scalar<int?>("SELECT WorkflowStepRoleId FROM dbo.WorkflowSteps WHERE Name='In Review'"));

        await db.Execute("UPDATE dbo.WorkflowSteps SET WorkflowStepRoleId=3 WHERE Name='In Review'; UPDATE dbo.WorkflowStepRoles SET Name='Old Review Label' WHERE Id=3;");
        await db.Execute(script);

        Assert.Equal(6, await db.Scalar<int>("SELECT COUNT(*) FROM dbo.WorkflowStepRoles"));
        Assert.Equal("In Review", await db.Scalar<string>("SELECT Name FROM dbo.WorkflowStepRoles WHERE Id=3"));
        Assert.Equal(3, await db.Scalar<int>("SELECT WorkflowStepRoleId FROM dbo.WorkflowSteps WHERE Name='In Review'"));

        await db.Execute("INSERT dbo.WorkflowSteps(WorkflowId, Name, SortOrder, WorkflowStepRoleId) VALUES(1, 'Build', 2, 2), (1, 'Verify', 3, 2)");
        Assert.Equal(2, await db.Scalar<int>("SELECT COUNT(*) FROM dbo.WorkflowSteps WHERE WorkflowStepRoleId=2"));
    }

    [SqlServerFact]
    public async Task WorkflowStepRoleMigrationRejectsConflictingSystemRoleNameWithoutChangingData()
    {
        await using var db = await IsolatedDatabase.Create();
        await db.Execute("""
            CREATE TABLE dbo.WorkflowSteps
            (
                Id INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_WorkflowSteps PRIMARY KEY,
                WorkflowId INT NOT NULL,
                Name NVARCHAR(120) NOT NULL,
                SortOrder INT NOT NULL
            );
            CREATE TABLE dbo.WorkflowStepRoles
            (
                Id INT NOT NULL PRIMARY KEY,
                Name NVARCHAR(60) COLLATE Latin1_General_100_CI_AS NOT NULL UNIQUE
            );
            INSERT dbo.WorkflowStepRoles(Id, Name) VALUES(99, 'Cancelled');
            """);

        var scriptPath = Path.Combine(RepositoryRoot(), "TimeKeeper.Data", "Scripts", "032-WorkflowStepRoles.sql");
        var script = await File.ReadAllTextAsync(scriptPath);
        var exception = await Assert.ThrowsAsync<SqlException>(() => db.Execute(script));

        Assert.Equal(51032, exception.Number);
        Assert.Equal(1, await db.Scalar<int>("SELECT COUNT(*) FROM dbo.WorkflowStepRoles"));
        Assert.Equal(99, await db.Scalar<int>("SELECT Id FROM dbo.WorkflowStepRoles WHERE Name='Cancelled'"));
        Assert.Null(await db.Scalar<int?>("SELECT COL_LENGTH('dbo.WorkflowSteps', 'WorkflowStepRoleId')"));
    }
    private static string RepositoryRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "TimeKeeper.sln"))) dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("Repository root not found.");
    }

    private sealed class IsolatedDatabase : IAsyncDisposable
    {
        private readonly string master, target, name;

        private IsolatedDatabase(string configuration)
        {
            name = "TimeKeeper_WorkflowTests_" + Guid.NewGuid().ToString("N");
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

        public async Task Execute(string sql)
        {
            await using var conn = new SqlConnection(target);
            await conn.OpenAsync();
            await using var cmd = new SqlCommand(sql, conn);
            await cmd.ExecuteNonQueryAsync();
        }

        public async Task<T> Scalar<T>(string sql)
        {
            await using var conn = new SqlConnection(target);
            await conn.OpenAsync();
            await using var cmd = new SqlCommand(sql, conn);
            var value = await cmd.ExecuteScalarAsync();
            return value == null || value == DBNull.Value ? default! : (T)value;
        }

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

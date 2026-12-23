using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Radzen;
using Radzen.Blazor;
using TimeKeeper.App.Components.Forms;
using TimeKeeper.App.Components.WorkItemComponents;
using TimeKeeper.Domain.Models;
using TimeKeeper.Domain.Services.Interfaces;
using Xunit;

namespace TimeKeeper.App.Tests.Components.Workflows;

public class WorkflowEditorTests
{
    [Fact]
    public void StepDropdownIsHiddenWhenTypeHasNoWorkflow()
    {
        using var context = CreateContext();
        var item = new WorkItem { WorkItemType = 1 };

        var form = context.Render<WorkItemForm>(parameters => parameters.Add(p => p.WorkItem, item));

        Assert.DoesNotContain("Workflow Step", form.Markup);
        Assert.Null(item.WorkflowStepId);
    }

    [Fact]
    public void NewActivityDefaultsToFirstStepAndShowsDropdown()
    {
        using var context = CreateContext();
        var item = new WorkItem { WorkItemType = 2 };

        var form = context.Render<WorkItemForm>(parameters => parameters.Add(p => p.WorkItem, item));

        Assert.Contains("Workflow Step", form.Markup);
        Assert.Equal(10, item.WorkflowStepId);
    }

    [Fact]
    public void ExistingActivityKeepsItsCurrentStep()
    {
        using var context = CreateContext();
        var item = new WorkItem { Id = 5, WorkItemType = 2, WorkflowStepId = 12 };

        context.Render<WorkItemForm>(parameters => parameters.Add(p => p.WorkItem, item));

        Assert.Equal(12, item.WorkflowStepId);
    }

    [Fact]
    public async Task ChangingTypeOfExistingActivityClearsStepAndRequiresChoice()
    {
        using var context = CreateContext();
        var item = new WorkItem { Id = 5, WorkItemType = 1, WorkflowStepId = null, ProjectId = 1, ActivityNumber = "1", Title = "t" };
        var form = context.Render<WorkItemForm>(parameters => parameters.Add(p => p.WorkItem, item));

        var types = form.FindComponents<RadzenDropDown<int?>>().First(d => d.Instance.Name == "ddlWorkItemType");
        await form.InvokeAsync(() => types.Instance.ValueChanged.InvokeAsync(2));

        Assert.Null(item.WorkflowStepId);
        Assert.False(await form.InvokeAsync(() => form.Instance.Validate()));

        var steps = form.FindComponents<RadzenDropDown<int?>>().First(d => d.Instance.Name == "ddlWorkflowStep");
        var workflowSteps = Assert.IsAssignableFrom<IEnumerable<WorkflowStep>>(steps.Instance.Data);
        var reviewSteps = workflowSteps
            .Where(step => step.Role == TimeKeeper.Domain.Enums.WorkflowStepRole.InReview)
            .Select(step => step.Id);
        Assert.Equal([11, 12], reviewSteps);
        await form.InvokeAsync(() => steps.Instance.ValueChanged.InvokeAsync(12));

        Assert.Equal(12, item.WorkflowStepId);
        Assert.True(await form.InvokeAsync(() => form.Instance.Validate()));
    }

    [Fact]
    public async Task ChangingNewActivityToWorkflowTypeSelectsFirstStepAndToPlainTypeClearsIt()
    {
        using var context = CreateContext();
        var item = new WorkItem { WorkItemType = 1 };
        var form = context.Render<WorkItemForm>(parameters => parameters.Add(p => p.WorkItem, item));
        var types = form.FindComponents<RadzenDropDown<int?>>().First(d => d.Instance.Name == "ddlWorkItemType");

        await form.InvokeAsync(() => types.Instance.ValueChanged.InvokeAsync(2));
        Assert.Equal(10, item.WorkflowStepId);

        await form.InvokeAsync(() => types.Instance.ValueChanged.InvokeAsync(1));
        Assert.Null(item.WorkflowStepId);
    }

    [Fact]
    public void WorkflowDropdownOffersEnabledWorkflowsAndKeepsDisabledCurrent()
    {
        var enabled = new List<Workflow> { new() { Id = 1, Name = "Dev" } };
        var type = new WorkItemType { WorkflowId = 9, WorkflowName = "Old" };

        var choices = WorkflowChoiceBuilder.Build(enabled, type);

        Assert.Equal(["Dev", "Old (Disabled)"], choices.Select(w => w.Name));
    }

    [Fact]
    public void FieldsRenderWorkflowDropdown()
    {
        using var context = CreateContext();
        var type = new WorkItemType { WorkflowId = 1 };

        var fields = context.Render<WorkItemTypeFields>(parameters => parameters
            .Add(p => p.Model, type)
            .Add(p => p.Workflows, new List<Workflow> { new() { Id = 1, Name = "Dev" } }));

        var dropdown = fields.FindComponent<RadzenDropDown<int?>>();
        Assert.Equal("None", dropdown.Instance.Placeholder);
        Assert.True(dropdown.Instance.AllowClear);
    }

    [Theory]
    [InlineData(3, "Dev", "3 existing Activities", "last step")]
    [InlineData(1, "Dev", "1 existing Activity", "first step")]
    [InlineData(2, null, "clear the workflow step of 2 existing Activities", "")]
    public void ConfirmationStatesCountAndEffect(int count, string? name, string countText, string effect)
    {
        var message = WorkflowChangeMessage.Build(count, name);

        Assert.Contains(countText, message);
        Assert.Contains(effect, message);
    }

    private static BunitContext CreateContext()
    {
        var context = new BunitContext();
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        context.Services.AddSingleton<IProjectService>(new ProjectServiceDouble());
        context.Services.AddSingleton<IWorkItemTypeService>(new TypeServiceDouble());
        context.Services.AddSingleton<IWorkflowService>(new WorkflowServiceDouble());
        return context;
    }

    private sealed class ProjectServiceDouble : IProjectService
    {
        public Task<Project> AddProject(Project model, Laborer user) => Task.FromResult(model);
        public Task<Project?> DeleteProject(int projectID) => Task.FromResult<Project?>(null);
        public Task<Project?> GetProjectByID(int projectID) => Task.FromResult<Project?>(null);
        public Task<List<Project>> GetProjects() => Task.FromResult(new List<Project>());
        public Task<bool> UpdateProject(Project model, Laborer user) => Task.FromResult(true);
    }

    private sealed class TypeServiceDouble : IWorkItemTypeService
    {
        public Task Delete(int id) => Task.CompletedTask;

        public Task<List<WorkItemType>> GetTypes(bool enabledOnly = false) => Task.FromResult(new List<WorkItemType>
        {
            new() { Id = 1, Name = "Task" },
            new() { Id = 2, Name = "Story", WorkflowId = 7, WorkflowName = "Dev" }
        });

        public Task Save(WorkItemType model, Laborer user, int? inReviewStepId = null) => Task.CompletedTask;
        public Task SetEnabled(int id, bool enabled, Laborer user) => Task.CompletedTask;
    }

    private sealed class WorkflowServiceDouble : IWorkflowService
    {
        public Task Delete(int id) => Task.CompletedTask;

        public Task<List<Workflow>> GetWorkflows(bool enabledOnly = false) => Task.FromResult(new List<Workflow>
        {
            new()
            {
                Id = 7,
                Name = "Dev",
                Steps =
                [
                    new() { Id = 12, Name = "Done", SortOrder = 3, Role = TimeKeeper.Domain.Enums.WorkflowStepRole.InReview },
                    new() { Id = 10, Name = "New", SortOrder = 1 },
                    new() { Id = 11, Name = "Review", SortOrder = 2, Role = TimeKeeper.Domain.Enums.WorkflowStepRole.InReview }
                ]
            }
        });

        public Task Save(Workflow model, Laborer user) => Task.CompletedTask;
        public Task SetEnabled(int id, bool enabled, Laborer user) => Task.CompletedTask;
    }
}

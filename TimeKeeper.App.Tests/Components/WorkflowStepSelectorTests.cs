using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Radzen.Blazor;
using TimeKeeper.App.Components;
using TimeKeeper.Domain.Models;
using TimeKeeper.Domain.Services.Interfaces;
using Xunit;

namespace TimeKeeper.App.Tests.Components.TimeEntryComponents;

public class WorkflowStepSelectorTests
{
    [Fact]
    public void IsHiddenWhenTypeHasNoWorkflow()
    {
        using var context = CreateContext();

        var cut = context.Render<WorkflowStepSelector>(p => p.Add(x => x.WorkItem, new WorkItem { Id = 1, WorkItemType = 1 }));

        Assert.DoesNotContain("Workflow Step", cut.Markup);
        Assert.Empty(cut.FindComponents<RadzenDropDown<int?>>());
    }

    [Fact]
    public void IsHiddenWithoutActivity()
    {
        using var context = CreateContext();

        var cut = context.Render<WorkflowStepSelector>();

        Assert.DoesNotContain("Workflow Step", cut.Markup);
    }

    [Fact]
    public void ListsStepsInOrderAndPreselectsCurrentStep()
    {
        using var context = CreateContext();

        var cut = context.Render<WorkflowStepSelector>(p => p.Add(x => x.WorkItem, new WorkItem { Id = 1, WorkItemType = 2, WorkflowStepId = 11 }));

        Assert.Contains("Workflow Step", cut.Markup);
        var dropdown = cut.FindComponent<RadzenDropDown<int?>>().Instance;
        Assert.Equal(11, dropdown.Value);
        Assert.Equal([10, 11, 12], ((IEnumerable<WorkflowStep>)dropdown.Data).Select(s => s.Id));
    }

    [Fact]
    public async Task PickingAStepRaisesValueChanged()
    {
        using var context = CreateContext();
        int? picked = null;
        var cut = context.Render<WorkflowStepSelector>(p => p
            .Add(x => x.WorkItem, new WorkItem { Id = 1, WorkItemType = 2, WorkflowStepId = 11 })
            .Add(x => x.ValueChanged, (int? v) => picked = v));

        var dropdown = cut.FindComponent<RadzenDropDown<int?>>();
        await cut.InvokeAsync(() => dropdown.Instance.ValueChanged.InvokeAsync(12));

        Assert.Equal(12, picked);
    }

    [Fact]
    public void RefreshesWhenSelectedActivityChanges()
    {
        using var context = CreateContext();
        var cut = context.Render<WorkflowStepSelector>(p => p.Add(x => x.WorkItem, new WorkItem { Id = 1, WorkItemType = 1 }));
        Assert.DoesNotContain("Workflow Step", cut.Markup);

        cut.Render(p => p.Add(x => x.WorkItem, new WorkItem { Id = 2, WorkItemType = 2, WorkflowStepId = 12 }));

        Assert.Equal(12, cut.FindComponent<RadzenDropDown<int?>>().Instance.Value);

        cut.Render(p => p.Add(x => x.WorkItem, new WorkItem { Id = 3, WorkItemType = 1 }));

        Assert.DoesNotContain("Workflow Step", cut.Markup);
    }

    private static BunitContext CreateContext()
    {
        var context = new BunitContext();
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        context.Services.AddSingleton<IWorkItemTypeService>(new TypeServiceDouble());
        context.Services.AddSingleton<IWorkflowService>(new WorkflowServiceDouble());
        return context;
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
                    new() { Id = 12, Name = "Done", SortOrder = 3 },
                    new() { Id = 10, Name = "New", SortOrder = 1 },
                    new() { Id = 11, Name = "Review", SortOrder = 2 }
                ]
            }
        });

        public Task Save(Workflow model, Laborer user) => Task.CompletedTask;
        public Task SetEnabled(int id, bool enabled, Laborer user) => Task.CompletedTask;
    }
}

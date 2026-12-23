using System.Reflection;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Radzen;
using Radzen.Blazor;
using TimeKeeper.App.Api.Services;
using TimeKeeper.App.Components.Dialogs;
using TimeKeeper.App.Components.WorkflowComponents;
using TimeKeeper.Domain.Enums;
using TimeKeeper.Domain.Models;
using TimeKeeper.Domain.Services.Interfaces;
using Xunit;

namespace TimeKeeper.App.Tests.Components.Workflows;

public class WorkflowManagerTests
{
    [Fact]
    public void GridListsNameStepCountAndTypesInUse()
    {
        using var context = CreateContext(new WorkflowServiceDouble());
        var rows = new List<Workflow>
        {
            NewWorkflow(1, "Dev", 3, typeCount: 2),
            NewWorkflow(2, "Support", 1, isEnabled: false)
        };

        var grid = context.Render<WorkflowGridComponent>(p => p.Add(c => c.Workflows, rows));

        Assert.Contains("Dev", grid.Markup);
        Assert.Contains("Support", grid.Markup);
        var cells = grid.FindAll("td").Select(td => td.TextContent.Trim()).ToList();
        Assert.Contains("3", cells);
        Assert.Contains("2", cells);
        var switches = grid.FindComponents<RadzenSwitch>();
        Assert.True(switches[0].Instance.Value);
        Assert.False(switches[1].Instance.Value);
    }

    [Fact]
    public async Task GridRaisesEnabledChange()
    {
        using var context = CreateContext(new WorkflowServiceDouble());
        var rows = new List<Workflow> { NewWorkflow(1, "Dev", 2) };
        (Workflow Workflow, bool Enabled)? received = null;
        var grid = context.Render<WorkflowGridComponent>(p => p
            .Add(c => c.Workflows, rows)
            .Add(c => c.OnEnabledChanged, change => received = change));

        var toggle = grid.FindComponent<RadzenSwitch>();
        await grid.InvokeAsync(() => toggle.Instance.Change.InvokeAsync(false));

        Assert.Equal((rows[0], false), received);
    }

    [Fact]
    public async Task AddingStepsAndSavingSendsOrderedWorkflow()
    {
        var service = new WorkflowServiceDouble();
        using var context = CreateContext(service);
        var dialog = context.Render<WorkflowEditorDialog>();

        await SetText(dialog, "txtWorkflowName", "Dev");
        await Click(dialog, "btnAddStep");
        await Click(dialog, "btnAddStep");
        await SetText(dialog, "txtStep0", "Open");
        await SetText(dialog, "txtStep1", "Done");
        await Click(dialog, "btnSave");

        var saved = Assert.Single(service.Saved);
        Assert.Equal("Dev", saved.Name);
        Assert.Equal(["Open", "Done"], saved.Steps.Select(s => s.Name));
        Assert.Equal([1, 2], saved.Steps.Select(s => s.SortOrder));
    }

    [Fact]
    public void StepRoleDropdownSortsAlphabeticallyAndPreservesUnassignedAndSelectedRole()
    {
        using var context = CreateContext(new WorkflowServiceDouble());
        var workflow = NewWorkflow(4, "Dev", 1);
        workflow.Steps[0].Role = WorkflowStepRole.InReview;
        var dialog = context.Render<WorkflowEditorDialog>(p => p.Add(c => c.Model, workflow));

        var dropdown = dialog.FindComponent<RadzenDropDown<WorkflowStepRole?>>();
        var options = Assert.IsAssignableFrom<IEnumerable<WorkflowStepRoleOption>>(dropdown.Instance.Data);

        Assert.Equal(
            ["Cancelled", "Done", "In Progress", "In Review", "In Test", "Queued"],
            options.Select(option => option.Name));
        Assert.Equal(WorkflowStepRole.InReview, dropdown.Instance.Value);
        Assert.True(dropdown.Instance.AllowClear);
        Assert.Equal("Unassigned", dropdown.Instance.Placeholder);
    }

    [Fact]
    public async Task MovingStepsReordersThem()
    {
        var service = new WorkflowServiceDouble();
        using var context = CreateContext(service);
        var model = NewWorkflow(4, "Dev", 3);
        var dialog = context.Render<WorkflowEditorDialog>(p => p.Add(c => c.Model, model));

        await Click(dialog, "btnStepDown0");
        await Click(dialog, "btnStepUp2");
        await Click(dialog, "btnSave");

        Assert.Equal(["Step 2", "Step 3", "Step 1"], service.Saved.Single().Steps.Select(s => s.Name));
        Assert.Equal(["Step 1", "Step 2", "Step 3"], model.Steps.Select(s => s.Name));
    }

    [Fact]
    public async Task DeletingStepRemovesItFromSavedWorkflow()
    {
        var service = new WorkflowServiceDouble();
        using var context = CreateContext(service);
        var dialog = context.Render<WorkflowEditorDialog>(p => p.Add(c => c.Model, NewWorkflow(4, "Dev", 3)));

        await Click(dialog, "btnStepDelete1");
        await Click(dialog, "btnSave");

        Assert.Equal(["Step 1", "Step 3"], service.Saved.Single().Steps.Select(s => s.Name));
    }

    [Fact]
    public async Task DuplicateStepNamesShowErrorAndAreNotSaved()
    {
        var service = new WorkflowServiceDouble();
        using var context = CreateContext(service);
        var dialog = context.Render<WorkflowEditorDialog>(p => p.Add(c => c.Model, NewWorkflow(4, "Dev", 2)));

        await SetText(dialog, "txtStep1", "step 1");
        await Click(dialog, "btnSave");

        Assert.Contains("Step names must be unique", dialog.Find("[role=alert]").TextContent);
        Assert.Empty(service.Saved);
    }

    [Fact]
    public async Task NoStepsShowsErrorAndMoreThanFiftyStepsCannotBeAdded()
    {
        var service = new WorkflowServiceDouble();
        using var context = CreateContext(service);
        var dialog = context.Render<WorkflowEditorDialog>();

        await SetText(dialog, "txtWorkflowName", "Dev");
        await Click(dialog, "btnSave");
        Assert.Contains("at least one step", dialog.Find("[role=alert]").TextContent);

        for (var index = 0; index < Workflow.MaxSteps + 2; index++)
        {
            await Click(dialog, "btnAddStep");
        }

        Assert.Equal(Workflow.MaxSteps, dialog.FindAll(".cb-workflow-step").Count);
        Assert.Empty(service.Saved);
    }

    [Fact]
    public async Task ServiceRuleViolationIsRenderedAndDialogStaysOpen()
    {
        var service = new WorkflowServiceDouble { SaveError = "Step 'Open' is in use and cannot be deleted." };
        using var context = CreateContext(service);
        var dialog = context.Render<WorkflowEditorDialog>(p => p.Add(c => c.Model, NewWorkflow(4, "Dev", 2)));

        await Click(dialog, "btnSave");

        Assert.Contains("is in use", dialog.Find("[role=alert]").TextContent);
    }

    private static BunitContext CreateContext(WorkflowServiceDouble service)
    {
        var context = new BunitContext();
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        context.Services.AddSingleton<IWorkflowService>(service);
        context.Services.AddSingleton(Throwing<IProjectService>());
        context.Services.AddSingleton(Throwing<ILaborerService>());
        context.Services.AddSingleton(Throwing<ITimeEntryService>());
        context.Services.AddSingleton(Throwing<IWorkItemService>());
        context.Services.AddSingleton(new SessionService { User = new Laborer() });
        context.Services.AddScoped<DialogService>();
        context.Services.AddScoped<NotificationService>();
        return context;
    }

    private static async Task Click(IRenderedComponent<WorkflowEditorDialog> dialog, string name)
    {
        var button = dialog.FindComponents<RadzenButton>().First(b => b.Instance.Attributes?["Name"] as string == name);
        await dialog.InvokeAsync(() => button.Instance.Click.InvokeAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs()));
    }

    private static Workflow NewWorkflow(int id, string name, int steps, int typeCount = 0, bool isEnabled = true)
    {
        return new Workflow
        {
            Id = id,
            IsNew = false,
            Name = name,
            IsEnabled = isEnabled,
            ActivityTypeCount = typeCount,
            Steps = [.. Enumerable.Range(1, steps).Select(i => new WorkflowStep { Id = id * 100 + i, Name = $"Step {i}", SortOrder = i })]
        };
    }

    private static async Task SetText(IRenderedComponent<WorkflowEditorDialog> dialog, string name, string value)
    {
        var box = dialog.FindComponents<RadzenTextBox>().First(b => b.Instance.Name == name);
        await dialog.InvokeAsync(() => box.Instance.ValueChanged.InvokeAsync(value));
    }

    private static T Throwing<T>() where T : class
    {
        return DispatchProxy.Create<T, ThrowingProxy>();
    }

    public class ThrowingProxy : DispatchProxy
    {
        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            throw new InvalidOperationException(targetMethod?.Name);
        }
    }

    public sealed class WorkflowServiceDouble : IWorkflowService
    {
        public string? SaveError { get; set; }

        public List<Workflow> Saved { get; } = [];

        public Task Delete(int id) => Task.CompletedTask;

        public Task<List<Workflow>> GetWorkflows(bool enabledOnly = false) => Task.FromResult(new List<Workflow>());

        public Task Save(Workflow model, Laborer user)
        {
            if (this.SaveError != null) throw new InvalidOperationException(this.SaveError);
            this.Saved.Add(model);
            return Task.CompletedTask;
        }

        public Task SetEnabled(int id, bool enabled, Laborer user) => Task.CompletedTask;
    }
}

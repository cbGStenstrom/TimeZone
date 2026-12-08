using Microsoft.AspNetCore.Components;
using TimeKeeper.Domain.Models;
using TimeKeeper.Domain.Services.Interfaces;

namespace TimeKeeper.App.Components;

/// <summary>
///  Lets the user choose the workflow step of an activity while entering time. It renders only
///  when the activity's type has a workflow and is preselected to the activity's current step.
/// </summary>
public partial class WorkflowStepSelector : ComponentBase
{
    #region injected services

    [Inject]
    public IWorkflowService WorkflowSvc { get; set; } = default!;

    [Inject]
    public IWorkItemTypeService TypeSvc { get; set; } = default!;

    #endregion injected services

    #region parameters

    /// <summary>
    ///  Gets or sets the activity the time entry belongs to.
    /// </summary>
    [Parameter]
    public WorkItem? WorkItem { get; set; }

    /// <summary>
    ///  Gets or sets the step requested by the user, or <see langword="null"/> when the user has
    ///  not changed it.
    /// </summary>
    [Parameter]
    public int? Value { get; set; }

    /// <summary>
    ///  Gets or sets the callback invoked when the user picks a step.
    /// </summary>
    [Parameter]
    public EventCallback<int?> ValueChanged { get; set; }

    #endregion parameters

    #region properties

    /// <summary>
    ///  Gets the ordered steps of the activity's workflow; empty when there is none.
    /// </summary>
    List<WorkflowStep> Steps { get; set; } = [];

    /// <summary>
    ///  Gets the step shown in the dropdown: the user's choice, otherwise the activity's current step.
    /// </summary>
    int? DisplayedStepId => this.Value ?? this.WorkItem?.WorkflowStepId;

    #endregion properties

    #region data

    int? _loadedWorkItemId;
    int? _loadedTypeId;
    bool _loaded;

    /// <summary>
    ///  Loads the steps of the workflow assigned to the activity's type.
    /// </summary>
    async Task LoadSteps()
    {
        var typeId = this.WorkItem?.WorkItemType ?? this.WorkItem?.Type?.Id;
        var workflowId = this.WorkItem?.Type?.WorkflowId;

        if (workflowId == null && typeId != null)
        {
            workflowId = (await this.TypeSvc.GetTypes()).FirstOrDefault(t => t.Id == typeId)?.WorkflowId;
        }

        var workflow = workflowId == null ? null : (await this.WorkflowSvc.GetWorkflows()).FirstOrDefault(w => w.Id == workflowId);
        this.Steps = workflow?.Steps.OrderBy(s => s.SortOrder).ToList() ?? [];
    }

    #endregion data

    #region lifecycle

    protected override async Task OnParametersSetAsync()
    {
        // Reload only when the selected activity or its type changes so the list follows the selection.
        var typeId = this.WorkItem?.WorkItemType ?? this.WorkItem?.Type?.Id;
        if (this._loaded && this._loadedWorkItemId == this.WorkItem?.Id && this._loadedTypeId == typeId) return;

        this._loaded = true;
        this._loadedWorkItemId = this.WorkItem?.Id;
        this._loadedTypeId = typeId;
        await this.LoadSteps();
    }

    #endregion lifecycle

    #region event handlers

    /// <summary>
    ///  Reports the step picked by the user; any step of the workflow may be chosen.
    /// </summary>
    /// <param name="stepId">
    ///  The selected step identifier.</param>
    async Task ddlWorkflowStep_OnValueChanged(int? stepId)
    {
        this.Value = stepId;
        await this.ValueChanged.InvokeAsync(stepId);
    }

    #endregion event handlers
}

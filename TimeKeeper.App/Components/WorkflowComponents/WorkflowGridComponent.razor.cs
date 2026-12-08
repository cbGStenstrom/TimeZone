using Microsoft.AspNetCore.Components;
using TimeKeeper.Domain.Models;

namespace TimeKeeper.App.Components.WorkflowComponents;

public partial class WorkflowGridComponent : CbComponentBase
{
    #region parameters

    /// <summary>
    ///  Gets or sets the callback raised when the user asks to delete a workflow.
    /// </summary>
    [Parameter]
    public EventCallback<Workflow> OnDelete { get; set; }

    /// <summary>
    ///  Gets or sets the callback raised when the user asks to edit a workflow.
    /// </summary>
    [Parameter]
    public EventCallback<Workflow> OnEdit { get; set; }

    /// <summary>
    ///  Gets or sets the callback raised when the user toggles the enabled switch.
    /// </summary>
    [Parameter]
    public EventCallback<(Workflow Workflow, bool Enabled)> OnEnabledChanged { get; set; }

    /// <summary>
    ///  Gets or sets the workflows displayed.
    /// </summary>
    [Parameter]
    public IEnumerable<Workflow> Workflows { get; set; } = [];

    #endregion parameters

    #region event handlers

    /// <summary>
    ///  Raises <see cref="OnDelete"/> for the workflow.
    /// </summary>
    /// <param name="workflow">
    ///  The workflow to delete.</param>
    /// <returns>
    ///  A task that represents the asynchronous operation.</returns>
    private Task btnDelete_OnClick(Workflow workflow) => this.OnDelete.InvokeAsync(workflow);

    /// <summary>
    ///  Raises <see cref="OnEdit"/> for the workflow.
    /// </summary>
    /// <param name="workflow">
    ///  The workflow to edit.</param>
    /// <returns>
    ///  A task that represents the asynchronous operation.</returns>
    private Task btnEdit_OnClick(Workflow workflow) => this.OnEdit.InvokeAsync(workflow);

    /// <summary>
    ///  Raises <see cref="OnEnabledChanged"/> for the workflow.
    /// </summary>
    /// <param name="workflow">
    ///  The workflow toggled.</param>
    /// <param name="enabled">
    ///  The requested enabled state.</param>
    /// <returns>
    ///  A task that represents the asynchronous operation.</returns>
    private Task swEnabled_OnChange(Workflow workflow, bool enabled)
    {
        return this.OnEnabledChanged.InvokeAsync((workflow, enabled));
    }

    #endregion event handlers
}

using Microsoft.AspNetCore.Components;
using Radzen;
using TimeKeeper.App.Components.Dialogs;
using TimeKeeper.App.Components.Pages;
using TimeKeeper.Domain.Models;
using TimeKeeper.Domain.Services.Interfaces;

namespace TimeKeeper.App.Pages;

public partial class WorkflowManagerPage : CbPageBase
{
    #region dependencies

    [Inject]
    protected ILogger<WorkflowManagerPage> Logger { get; set; } = default!;

    [Inject]
    public IWorkflowService WorkflowSvc { get; set; } = default!;

    #endregion dependencies

    #region properties

    protected string? FilterText
    {
        get => this._filterText;
        set
        {
            if (this._filterText == value) return;
            this._filterText = value;
            this.ApplyFilter();
        }
    }

    private string? _filterText;

    /// <summary>
    ///  Gets all workflows loaded from the service.
    /// </summary>
    private List<Workflow> Rows { get; set; } = [];

    /// <summary>
    ///  Gets the workflows visible under the current filter.
    /// </summary>
    private IEnumerable<Workflow> VisibleRows { get; set; } = [];

    #endregion properties

    #region data

    /// <summary>
    ///  Reloads the workflows from the service and reapplies the filter.
    /// </summary>
    /// <returns>
    ///  A task that represents the asynchronous operation.</returns>
    private async Task ReloadWorkflows()
    {
        this.Rows = await this.WorkflowSvc.GetWorkflows();
        this.ApplyFilter();
    }

    #endregion data

    #region lifecycle

    /// <summary>
    ///  Loads the workflows when a user session is available.
    /// </summary>
    /// <returns>
    ///  A task that represents the asynchronous operation.</returns>
    protected override async Task OnInitializedAsync()
    {
        await base.OnInitializedAsync();
        if (this.SessionSvc.User != null)
        {
            await this.ReloadWorkflows();
        }
    }

    #endregion lifecycle

    #region event handlers

    /// <summary>
    ///  Opens the dialog to add a workflow.
    /// </summary>
    /// <returns>
    ///  A task that represents the asynchronous operation.</returns>
    private async Task btnAdd_OnClick()
    {
        await this.OpenEditor(null);
    }

    /// <summary>
    ///  Deletes the workflow, or offers to disable it when Activity Types use it.
    /// </summary>
    /// <param name="workflow">
    ///  The workflow to delete.</param>
    /// <returns>
    ///  A task that represents the asynchronous operation.</returns>
    private async Task WorkflowGrid_OnDelete(Workflow workflow)
    {
        var inUse = workflow.ActivityTypeCount > 0;

        // WHAT: Offer disabling instead of deleting a workflow that Activity Types use.
        // WHY: Deleting would orphan the types' workflow and their activities' step history.
        var message = inUse
            ? "This workflow is used by Activity Types and cannot be deleted. Disable it instead? It can no longer be newly assigned; existing assignments are kept."
            : "Permanently delete this workflow?";
        if (await this.Confirm(message) != true) return;

        try
        {
            if (inUse)
            {
                await this.WorkflowSvc.SetEnabled(workflow.Id, false, this.SessionSvc.User!);
            }
            else
            {
                await this.WorkflowSvc.Delete(workflow.Id);
            }
        }
        catch (InvalidOperationException ex)
        {
            await this.DialogSvc.Alert(ex.Message, "Workflow");
        }
        catch (Exception ex)
        {
            this.Logger.LogError(ex, "Error deleting workflow {WorkflowId}", workflow.Id);
            await this.DialogSvc.Alert("An error occurred while deleting the workflow.", "Delete Failed");
        }

        await this.ReloadWorkflows();
    }

    /// <summary>
    ///  Opens the dialog to edit the workflow.
    /// </summary>
    /// <param name="workflow">
    ///  The workflow to edit.</param>
    /// <returns>
    ///  A task that represents the asynchronous operation.</returns>
    private async Task WorkflowGrid_OnEdit(Workflow workflow)
    {
        await this.OpenEditor(workflow);
    }

    /// <summary>
    ///  Enables or disables the workflow.
    /// </summary>
    /// <param name="change">
    ///  The workflow and requested state.</param>
    /// <returns>
    ///  A task that represents the asynchronous operation.</returns>
    private async Task WorkflowGrid_OnEnabledChanged((Workflow Workflow, bool Enabled) change)
    {
        try
        {
            await this.WorkflowSvc.SetEnabled(change.Workflow.Id, change.Enabled, this.SessionSvc.User!);
        }
        catch (Exception ex)
        {
            this.Logger.LogError(ex, "Error changing enabled state of workflow {WorkflowId}", change.Workflow.Id);
            await this.DialogSvc.Alert("An error occurred while updating the workflow.", "Save Failed");
        }

        await this.ReloadWorkflows();
    }

    #endregion event handlers

    #region private

    /// <summary>
    ///  Filters the workflows by name or description (case-insensitive).
    /// </summary>
    private void ApplyFilter()
    {
        var text = this.FilterText?.Trim();

        this.VisibleRows = string.IsNullOrEmpty(text)
            ? this.Rows
            : [.. this.Rows.Where(row =>
                row.Name.Contains(text, StringComparison.OrdinalIgnoreCase) ||
                row.Description?.Contains(text, StringComparison.OrdinalIgnoreCase) == true)];
    }

    /// <summary>
    ///  Displays a confirmation dialog for a workflow action.
    /// </summary>
    /// <param name="message">
    ///  The confirmation message.</param>
    /// <returns>
    ///  A task that resolves to <see langword="true"/> when confirmed.</returns>
    private Task<bool?> Confirm(string message)
    {
        return this.DialogSvc.Confirm(message, "Workflow", new ConfirmOptions { OkButtonText = "Yes", CancelButtonText = "No" });
    }

    /// <summary>
    ///  Opens the editor dialog and reloads when it saved.
    /// </summary>
    /// <param name="workflow">
    ///  The workflow to edit, or <see langword="null"/> to add one.</param>
    /// <returns>
    ///  A task that represents the asynchronous operation.</returns>
    private async Task OpenEditor(Workflow? workflow)
    {
        var parameters = new Dictionary<string, object?> { [nameof(WorkflowEditorDialog.Model)] = workflow };
        var title = workflow == null ? "Add New Workflow" : "Edit Workflow";

        if (await this.DialogSvc.OpenAsync<WorkflowEditorDialog>(title, parameters, new DialogOptions { Width = "600px" }) == true)
        {
            await this.ReloadWorkflows();
        }
    }

    #endregion private
}

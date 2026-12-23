using Microsoft.AspNetCore.Components;
using TimeKeeper.Domain.Enums;
using TimeKeeper.Domain.Models;
using TimeKeeper.Domain.Services.Interfaces;

namespace TimeKeeper.App.Components.Dialogs;

public partial class WorkflowEditorDialog : CbComponentBase
{
    #region parameters

    /// <summary>
    ///  Gets or sets the workflow to edit, or <see langword="null"/> to add a new one.
    /// </summary>
    [Parameter]
    public Workflow? Model { get; set; }

    #endregion parameters

    #region dependencies

    [Inject]
    private IWorkflowService WorkflowSvc { get; set; } = default!;

    #endregion dependencies

    #region properties

    private bool Busy { get; set; }

    /// <summary>
    ///  Gets the working copy edited by the dialog, so cancelling never alters the grid row.
    /// </summary>
    private Workflow Draft { get; set; } = new();

    private string? Error { get; set; }

    /// <summary>
    ///  Gets the fixed role options shown for each step.
    /// </summary>
    private IReadOnlyList<WorkflowStepRoleOption> RoleOptions { get; } = WorkflowStepRoles.Options;

    #endregion properties

    #region lifecycle

    /// <summary>
    ///  Creates the working copy from <see cref="Model"/>.
    /// </summary>
    protected override void OnInitialized()
    {
        base.OnInitialized();
        this.Draft = this.Model == null ? new Workflow() : CloneWorkflow(this.Model);
    }

    #endregion lifecycle

    #region event handlers

    /// <summary>
    ///  Appends a blank step.
    /// </summary>
    private void btnAddStep_OnClick()
    {
        if (this.Draft.Steps.Count >= Workflow.MaxSteps) return;
        this.Draft.Steps.Add(new WorkflowStep());
    }

    /// <summary>
    ///  Closes the dialog without saving.
    /// </summary>
    private void btnCancel_OnClick()
    {
        this.DialogSvc.Close(null);
    }

    /// <summary>
    ///  Removes the step at the position.
    /// </summary>
    /// <param name="position">
    ///  The zero-based step position.</param>
    private void btnDeleteStep_OnClick(int position)
    {
        this.Draft.Steps.RemoveAt(position);
    }

    /// <summary>
    ///  Moves the step one position down.
    /// </summary>
    /// <param name="position">
    ///  The zero-based step position.</param>
    private void btnMoveDown_OnClick(int position)
    {
        this.Swap(position, position + 1);
    }

    /// <summary>
    ///  Moves the step one position up.
    /// </summary>
    /// <param name="position">
    ///  The zero-based step position.</param>
    private void btnMoveUp_OnClick(int position)
    {
        this.Swap(position, position - 1);
    }

    /// <summary>
    ///  Validates and saves the workflow, closing the dialog or showing the error.
    /// </summary>
    /// <remarks>
    ///  Domain rules (unique names, 1-50 steps) are checked first; the service then enforces
    ///  rules that need the database, such as steps or workflows that are in use.</remarks>
    /// <returns>
    ///  A task that represents the asynchronous operation.</returns>
    private async Task btnSave_OnClick()
    {
        this.Busy = true;
        this.Error = null;
        try
        {
            this.Draft.Validate();

            for (var index = 0; index < this.Draft.Steps.Count; index++)
            {
                this.Draft.Steps[index].SortOrder = index + 1;
            }

            await this.WorkflowSvc.Save(this.Draft, this.SessionService.User!);
            this.DialogSvc.Close(true);
        }
        catch (InvalidOperationException ex)
        {
            this.Error = ex.Message;
        }
        finally
        {
            this.Busy = false;
        }
    }

    #endregion event handlers

    #region private

    /// <summary>
    ///  Creates a deep copy of a workflow so edits can be abandoned.
    /// </summary>
    /// <param name="source">
    ///  The workflow to copy.</param>
    /// <returns>
    ///  The copy.</returns>
    private static Workflow CloneWorkflow(Workflow source)
    {
        return new Workflow
        {
            Id = source.Id,
            IsNew = source.IsNew,
            Name = source.Name,
            Description = source.Description,
            IsEnabled = source.IsEnabled,
            ActivityTypeCount = source.ActivityTypeCount,
            CreatedBy = source.CreatedBy,
            CreatedDate = source.CreatedDate,
            UpdatedBy = source.UpdatedBy,
            UpdatedDate = source.UpdatedDate,
            Steps = [.. source.Steps.Select(step => new WorkflowStep
            {
                Id = step.Id,
                Name = step.Name,
                Role = step.Role,
                SortOrder = step.SortOrder,
                CreatedBy = step.CreatedBy,
                CreatedDate = step.CreatedDate,
                UpdatedBy = step.UpdatedBy,
                UpdatedDate = step.UpdatedDate
            })]
        };
    }

    /// <summary>
    ///  Swaps two steps when both positions exist.
    /// </summary>
    /// <param name="first">
    ///  The first position.</param>
    /// <param name="second">
    ///  The second position.</param>
    private void Swap(int first, int second)
    {
        if (second < 0 || second >= this.Draft.Steps.Count) return;
        (this.Draft.Steps[first], this.Draft.Steps[second]) = (this.Draft.Steps[second], this.Draft.Steps[first]);
    }

    #endregion private
}

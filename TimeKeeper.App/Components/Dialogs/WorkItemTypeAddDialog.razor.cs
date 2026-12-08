using Microsoft.AspNetCore.Components;
using TimeKeeper.Domain.Models;
using TimeKeeper.Domain.Services.Interfaces;

namespace TimeKeeper.App.Components.Dialogs;

public partial class WorkItemTypeAddDialog : CbComponentBase
{
    #region dependencies

    [Inject]
    private IWorkflowService WorkflowSvc { get; set; } = default!;

    [Inject]
    private IWorkItemTypeService TypeService { get; set; } = default!;

    #endregion dependencies

    #region properties

    private bool Busy { get; set; }

    private WorkItemType Draft { get; set; } = new();

    private string? Error { get; set; }

    private List<Workflow> Workflows { get; set; } = [];

    #endregion properties

    #region lifecycle

    /// <summary>
    ///  Loads the enabled workflows offered for the new type.
    /// </summary>
    /// <returns>
    ///  A task that represents the asynchronous operation.</returns>
    protected override async Task OnInitializedAsync()
    {
        await base.OnInitializedAsync();
        this.Workflows = await this.WorkflowSvc.GetWorkflows(true);
    }

    #endregion lifecycle

    #region event handlers

    /// <summary>
    ///  Saves the new Activity Type and closes the dialog, or shows the error.
    /// </summary>
    /// <returns>
    ///  A task that represents the asynchronous operation.</returns>
    private async Task btnAdd_OnClick()
    {
        this.Busy = true;
        try
        {
            await this.TypeService.Save(this.Draft, this.SessionService.User!);
            this.DialogSvc.Close(true);
        }
        catch (Exception ex)
        {
            this.Error = ex.Message;
        }
        finally
        {
            this.Busy = false;
        }
    }

    /// <summary>
    ///  Closes the dialog without saving.
    /// </summary>
    private void btnCancel_OnClick()
    {
        this.DialogSvc.Close(null);
    }

    #endregion event handlers
}

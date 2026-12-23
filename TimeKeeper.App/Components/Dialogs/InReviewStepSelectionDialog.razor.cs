using Microsoft.AspNetCore.Components;
using TimeKeeper.Domain.Models;

namespace TimeKeeper.App.Components.Dialogs;

public partial class InReviewStepSelectionDialog : CbComponentBase
{
    #region parameters

    /// <summary>
    ///  Gets or sets the candidate In Review steps.
    /// </summary>
    [Parameter]
    public IReadOnlyList<WorkflowStep> Steps { get; set; } = [];

    #endregion parameters

    #region properties

    /// <summary>
    ///  Gets or sets the selected step identifier.
    /// </summary>
    private int? SelectedStepId { get; set; }

    #endregion properties

    #region event handlers

    /// <summary>
    ///  Closes the dialog without selecting a step.
    /// </summary>
    private void btnCancel_OnClick()
    {
        base.DialogSvc.Close(null);
    }

    /// <summary>
    ///  Returns the selected step to the caller.
    /// </summary>
    private void btnContinue_OnClick()
    {
        if (this.SelectedStepId is not int selectedStepId) return;
        base.DialogSvc.Close(selectedStepId);
    }

    #endregion event handlers
}

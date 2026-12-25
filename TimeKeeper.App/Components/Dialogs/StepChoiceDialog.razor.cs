using Microsoft.AspNetCore.Components;
using TimeKeeper.Domain.Models;

namespace TimeKeeper.App.Components.Dialogs;

/// <summary>
///  Asks the user to choose one of several workflow steps.
/// </summary>
/// <remarks>
///  Closes with the chosen step identifier on confirm and with <see langword="null"/> on cancel.</remarks>
public partial class StepChoiceDialog : CbComponentBase
{
    #region parameters

    /// <summary>
    ///  Gets or sets the text shown above the choice.
    /// </summary>
    [Parameter]
    public string Prompt { get; set; } = "Select a step.";

    /// <summary>
    ///  Gets or sets the steps to choose from.
    /// </summary>
    [Parameter]
    public IReadOnlyList<WorkflowStep> Steps { get; set; } = [];

    #endregion parameters

    #region properties

    /// <summary>
    ///  Gets or sets the identifier of the selected step.
    /// </summary>
    private int? SelectedStepId { get; set; }

    #endregion properties

    #region event handlers

    /// <summary>
    ///  Closes the dialog without a result.
    /// </summary>
    private void Cancel_OnClick()
    {
        base.DialogSvc.Close(null);
    }

    /// <summary>
    ///  Closes the dialog with the selected step.
    /// </summary>
    private void Confirm_OnClick()
    {
        base.DialogSvc.Close(this.SelectedStepId);
    }

    #endregion event handlers
}

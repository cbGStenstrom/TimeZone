using Microsoft.AspNetCore.Components;
using TimeKeeper.App.Api.Enums;

namespace TimeKeeper.App.Components.Dialogs;

public partial class UnsavedChangesDialog : CbComponentBase
{
    #region parameters

    /// <summary>
    ///  Gets or sets the question shown to the user.
    /// </summary>
    [Parameter]
    public string Message { get; set; } = "You have unsaved changes.";

    #endregion parameters

    #region event handlers

    /// <summary>
    ///  Closes the dialog, keeping the edited row as it is.
    /// </summary>
    private void btnCancel_OnClick()
    {
        this.DialogSvc.Close(UnsavedChangesChoice.Cancel);
    }

    /// <summary>
    ///  Closes the dialog, asking for the edits to be thrown away.
    /// </summary>
    private void btnDiscard_OnClick()
    {
        this.DialogSvc.Close(UnsavedChangesChoice.Discard);
    }

    /// <summary>
    ///  Closes the dialog, asking for the edits to be saved.
    /// </summary>
    private void btnSave_OnClick()
    {
        this.DialogSvc.Close(UnsavedChangesChoice.Save);
    }

    #endregion event handlers
}

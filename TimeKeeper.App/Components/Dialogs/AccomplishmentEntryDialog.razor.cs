using Microsoft.AspNetCore.Components;
using TimeKeeper.App.Api.Utilities;

namespace TimeKeeper.App.Components.Dialogs;

/// <summary>
///  Collects an HTML accomplishment and confirms or cancels the action that needs it.
/// </summary>
/// <remarks>
///  Closes with the accomplishment text on confirm and with <see langword="null"/> on cancel.</remarks>
public partial class AccomplishmentEntryDialog : CbComponentBase
{
    #region parameters

    /// <summary>
    ///  Gets or sets the text of the confirm button.
    /// </summary>
    [Parameter]
    public string ConfirmText { get; set; } = "Save";

    /// <summary>
    ///  Gets or sets the initial accomplishment text.
    /// </summary>
    [Parameter]
    public string? InitialAccomplishment { get; set; }

    /// <summary>
    ///  Gets or sets whether the user is offered the choice to end the running time entry or keep it
    ///  open. When set the dialog closes with an <see cref="AccomplishmentEntryResult"/>.
    /// </summary>
    [Parameter]
    public bool ShowEndWorkOption { get; set; }

    /// <summary>
    ///  Gets or sets whether the accomplishment editor is shown.
    /// </summary>
    [Parameter]
    public bool ShowEditor { get; set; } = true;

    #endregion parameters

    #region properties

    /// <summary>
    ///  Gets or sets the accomplishment being edited.
    /// </summary>
    private string? Accomplishment { get; set; }

    /// <summary>
    ///  Gets or sets whether the running time entry is ended.
    /// </summary>
    private bool EndWork { get; set; } = true;

    /// <summary>
    ///  Gets the editor control identity.
    /// </summary>
    private string EditorId { get; } = StringUtilities.CreateControlId();

    #endregion properties

    #region lifecycle

    /// <inheritdoc/>
    protected override void OnInitialized()
    {
        base.OnInitialized();
        this.Accomplishment = this.InitialAccomplishment;
    }

    #endregion lifecycle

    #region event handlers

    /// <summary>
    ///  Closes the dialog without a result.
    /// </summary>
    private void Cancel_OnClick()
    {
        base.DialogSvc.Close(null);
    }

    /// <summary>
    ///  Closes the dialog with the entered accomplishment.
    /// </summary>
    private void Confirm_OnClick()
    {
        string text = this.Accomplishment ?? string.Empty;
        base.DialogSvc.Close(this.ShowEndWorkOption ? new AccomplishmentEntryResult(text, this.EndWork) : text);
    }

    #endregion event handlers
}

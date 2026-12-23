using Microsoft.AspNetCore.Components;
using TimeKeeper.Domain.Models;
using TimeKeeper.Domain.Services.Interfaces;

namespace TimeKeeper.App.Components.Dialogs;

public partial class ActivityCategoryAddDialog : CbComponentBase
{
    #region dependencies

    [Inject]
    private IActivityCategoryService CategoryService { get; set; } = default!;

    #endregion dependencies

    #region parameters

    /// <summary>
    ///  Gets or sets the Kinds that can be chosen for the category.
    /// </summary>
    [Parameter]
    public IEnumerable<ActivityCategoryKind> Kinds { get; set; } = [];

    #endregion parameters

    #region properties

    private bool Busy { get; set; }

    private ActivityCategory Draft { get; set; } = new();

    private string? Error { get; set; }

    #endregion properties

    #region event handlers

    /// <summary>
    ///  Saves the new category and closes the dialog, or shows the validation error.
    /// </summary>
    /// <returns>
    ///  A task that represents the asynchronous operation.</returns>
    private async Task btnAdd_OnClick()
    {
        if (this.Draft.KindId == null && !string.IsNullOrWhiteSpace(this.Draft.Name))
        {
            this.Error = null;
            await this.DialogSvc.Alert(ActivityCategory.KindRequiredMessage, "Kind Required");
            return;
        }

        this.Busy = true;
        try
        {
            await this.CategoryService.Save(this.Draft, this.SessionService.User!);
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

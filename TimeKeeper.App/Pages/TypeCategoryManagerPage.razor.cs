using Microsoft.AspNetCore.Components;
using Radzen;
using TimeKeeper.App.Components.Dialogs;
using TimeKeeper.App.Components.Pages;
using TimeKeeper.Domain.Models;
using TimeKeeper.Domain.Services.Interfaces;

namespace TimeKeeper.App.Pages;

public partial class TypeCategoryManagerPage : CbPageBase
{
    #region dependencies

    [Inject]
    protected ILogger<TypeCategoryManagerPage> Logger { get; set; } = default!;

    [Inject]
    public IActivityCategoryService CategorySvc { get; set; } = default!;

    #endregion dependencies

    #region properties

    /// <summary>
    ///  Gets the categories shown in the grid.
    /// </summary>
    private List<ActivityCategory> Categories { get; set; } = [];

    /// <summary>
    ///  Gets the Kinds a category can be assigned.
    /// </summary>
    private List<ActivityCategoryKind> Kinds { get; set; } = [];

    #endregion properties

    #region lifecycle

    /// <summary>
    ///  Loads the categories when a user session is available.
    /// </summary>
    /// <returns>
    ///  A task that represents the asynchronous operation.</returns>
    protected override async Task OnInitializedAsync()
    {
        await base.OnInitializedAsync();
        if (this.SessionSvc.User != null)
        {
            this.Kinds = await this.CategorySvc.GetKinds();
            await this.ReloadCategories();
        }
    }

    #endregion lifecycle

    #region event handlers

    /// <summary>
    ///  Opens the Add Category dialog and reloads on success.
    /// </summary>
    /// <returns>
    ///  A task that represents the asynchronous operation.</returns>
    private async Task btnAdd_OnClick()
    {
        if (await this.DialogSvc.OpenAsync<ActivityCategoryAddDialog>(
                "Add New Category",
                new Dictionary<string, object> { { nameof(ActivityCategoryAddDialog.Kinds), this.Kinds } }) == true)
        {
            await this.ReloadCategories();
        }
    }

    /// <summary>
    ///  Confirms and deletes a category that is not in use.
    /// </summary>
    /// <param name="category">
    ///  The category to delete.</param>
    /// <returns>
    ///  A task that represents the asynchronous operation.</returns>
    private async Task DataGrid_OnDelete(ActivityCategory category)
    {
        // WHAT: Block deletion of a category that is still associated with types or activities.
        // WHY: Delete stays enabled so the user learns why it is refused; the domain also guards this.
        if (category.IsInUse)
        {
            await this.DialogSvc.Alert("This Category cannot be deleted while it is associated with an Activity Type.", "Delete Category");
            return;
        }

        var confirmed = await this.DialogSvc.Confirm(
            "Permanently delete this Category?",
            "Type Category",
            new ConfirmOptions { OkButtonText = "Yes", CancelButtonText = "No" });
        if (confirmed != true) return;

        try
        {
            await this.CategorySvc.Delete(category.Id);
        }
        catch (InvalidOperationException ex)
        {
            await this.DialogSvc.Alert(ex.Message, "Delete Failed");
        }
        catch (Exception ex)
        {
            this.Logger.LogError(ex, "Error deleting category with ID {CategoryId}", category.Id);
            await this.DialogSvc.Alert("An error occurred while deleting the category.", "Delete Failed");
        }

        await this.ReloadCategories();
    }

    /// <summary>
    ///  Saves an edited category.
    /// </summary>
    /// <param name="category">
    ///  The edited category.</param>
    /// <returns>
    ///  An error message to show on the row, or <see langword="null"/> when the save succeeded.</returns>
    private async Task<string?> DataGrid_OnSave(ActivityCategory category)
    {
        try
        {
            await this.CategorySvc.Save(category, this.SessionSvc.User!);
        }
        catch (InvalidOperationException ex)
        {
            return ex.Message;
        }
        catch (Exception ex)
        {
            this.Logger.LogError(ex, "Error saving category with ID {CategoryId}", category.Id);
            return "An error occurred while saving the category.";
        }

        await this.ReloadCategories();
        return null;
    }

    #endregion event handlers

    #region private methods

    /// <summary>
    ///  Reloads the categories from the service.
    /// </summary>
    /// <returns>
    ///  A task that represents the asynchronous operation.</returns>
    private async Task ReloadCategories()
    {
        this.Categories = await this.CategorySvc.GetCategories();
    }

    #endregion private methods
}

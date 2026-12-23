using Microsoft.AspNetCore.Components;
using Radzen;
using Radzen.Blazor;
using TimeKeeper.App.Api.Enums;
using TimeKeeper.App.Components.Dialogs;
using TimeKeeper.Domain.Models;

namespace TimeKeeper.App.Components.WorkItemComponents;

public partial class ActivityCategoryGridComponent : CbComponentBase
{
    #region parameters

    /// <summary>
    ///  Gets or sets the categories shown in the grid.
    /// </summary>
    [Parameter]
    public IEnumerable<ActivityCategory> Categories { get; set; } = [];

    /// <summary>
    ///  Gets or sets the Kinds that can be chosen in edit mode.
    /// </summary>
    [Parameter]
    public IEnumerable<ActivityCategoryKind> Kinds { get; set; } = [];

    /// <summary>
    ///  Gets or sets the delete callback.
    /// </summary>
    [Parameter]
    public EventCallback<ActivityCategory> OnDelete { get; set; }

    /// <summary>
    ///  Gets or sets the save callback. It returns <see langword="true"/> when the save succeeded,
    ///  otherwise sets the error message to show.
    /// </summary>
    [Parameter]
    public Func<ActivityCategory, Task<string?>>? OnSave { get; set; }

    #endregion parameters

    #region properties

    /// <summary>
    ///  Gets or sets the validation or save error shown on the edited row.
    /// </summary>
    private string? Error { get; set; }

    #endregion properties

    #region fields

    private RadzenDataGrid<ActivityCategory> DataGrid = default!;

    private ActivityCategory? _editing;

    private string _originalName = "";

    private int? _originalKindId;

    private string? _originalKindName;

    #endregion fields

    #region event handlers

    /// <summary>
    ///  Abandons the edit of the row and restores its name.
    /// </summary>
    /// <param name="category">
    ///  The row being edited.</param>
    private void btnCancel_OnClick(ActivityCategory category)
    {
        this.StopEditing(true);
    }

    /// <summary>
    ///  Requests deletion of the category.
    /// </summary>
    /// <param name="category">
    ///  The category to delete.</param>
    /// <returns>
    ///  A task that represents the asynchronous operation.</returns>
    private async Task btnDelete_OnClick(ActivityCategory category)
    {
        if (this.OnDelete.HasDelegate)
        {
            await this.OnDelete.InvokeAsync(category);
        }
    }

    /// <summary>
    ///  Starts editing a row, first resolving unsaved changes on the row being edited.
    /// </summary>
    /// <param name="category">
    ///  The row to edit.</param>
    /// <returns>
    ///  A task that represents the asynchronous operation.</returns>
    private async Task btnEdit_OnClick(ActivityCategory category)
    {
        // WHAT: Only one row may be edited at a time.
        // WHY: Switching silently when nothing changed avoids a pointless prompt; otherwise the user
        //  decides whether to keep the edits.
        if (this._editing != null)
        {
            if (this._editing.Name != this._originalName || this._editing.KindId != this._originalKindId)
            {
                var choice = await this.DialogSvc.OpenAsync<UnsavedChangesDialog>(
                    "Unsaved changes",
                    new Dictionary<string, object>
                    {
                        { nameof(UnsavedChangesDialog.Message), "This Category has unsaved changes." }
                    });

                if (choice is not UnsavedChangesChoice answer || answer == UnsavedChangesChoice.Cancel) return;

                if (answer == UnsavedChangesChoice.Save)
                {
                    if (!await this.Save(this._editing)) return;
                }
                else
                {
                    this.StopEditing(true);
                }
            }
            else
            {
                this.StopEditing(true);
            }
        }

        this._originalName = category.Name;
        this._originalKindId = category.KindId;
        this._originalKindName = category.KindName;
        this._editing = category;
        this.Error = null;
        await this.DataGrid.EditRow(category);
    }

    /// <summary>
    ///  Saves the edited row.
    /// </summary>
    /// <param name="category">
    ///  The row being edited.</param>
    /// <returns>
    ///  A task that represents the asynchronous operation.</returns>
    private async Task btnSave_OnClick(ActivityCategory category)
    {
        await this.Save(category);
    }

    #endregion event handlers

    #region private methods

    /// <summary>
    ///  Saves a row through the save callback and leaves edit mode on success.
    /// </summary>
    /// <param name="category">
    ///  The row being edited.</param>
    /// <returns>
    ///  <see langword="true"/> when the row was saved.</returns>
    private async Task<bool> Save(ActivityCategory category)
    {
        this.Error = null;

        // WHAT: A missing Kind is reported in an alert dialog, but only once the name is present.
        // WHY: Name validation stays inline and takes precedence; the row stays in edit mode with its changes.
        if (category.KindId == null && !string.IsNullOrWhiteSpace(category.Name))
        {
            await this.DialogSvc.Alert(ActivityCategory.KindRequiredMessage, "Kind Required");
            return false;
        }

        if (this.OnSave != null)
        {
            this.Error = await this.OnSave(category);
        }

        if (this.Error != null) return false;

        // WHY: The row object may still be displayed after a reload, so show the chosen Kind right away.
        category.KindName = this.Kinds.FirstOrDefault(k => k.Id == category.KindId)?.Name ?? category.KindName;
        this.StopEditing(false);
        return true;
    }

    /// <summary>
    ///  Leaves edit mode.
    /// </summary>
    /// <param name="restore">
    ///  Whether the original name and kind are put back.</param>
    private void StopEditing(bool restore)
    {
        if (this._editing == null) return;

        var row = this._editing;
        if (restore)
        {
            row.Name = this._originalName;
            row.KindId = this._originalKindId;
            row.KindName = this._originalKindName;
        }
        this._editing = null;
        this.Error = null;
        this.DataGrid.CancelEditRow(row);
    }

    #endregion private methods
}

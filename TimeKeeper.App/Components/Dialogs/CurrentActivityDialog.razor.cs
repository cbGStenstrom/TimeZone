using Microsoft.AspNetCore.Components;
using Radzen;
using TimeKeeper.App.Api.Utilities;
using TimeKeeper.Domain.Models;

namespace TimeKeeper.App.Components.Dialogs;

/// <summary>
///  Completes current work and optionally selects and starts its replacement in the same modal.
/// </summary>
public partial class CurrentActivityDialog : CbComponentBase
{
    #region constants

    /// <summary>
    ///  Describes an unsuccessful workflow operation.
    /// </summary>
    private const string FailureMessage = "Unable to save or refresh current activity. Retry the action to continue.";

    #endregion constants

    #region parameters

    /// <summary>
    ///  Gets or sets the active entry; editable content is copied before use.
    /// </summary>
    [Parameter]
    public TimeEntry Entry { get; set; } = default!;

    /// <summary>
    ///  Gets or sets the awaited persisted-state refresh callback.
    /// </summary>
    [Parameter]
    public EventCallback<TimeEntry> OnSaved { get; set; }

    /// <summary>
    ///  Gets or sets whether completion continues to replacement selection.
    /// </summary>
    [Parameter]
    public bool SwitchActivity { get; set; }

    #endregion parameters

    #region dependencies

    /// <summary>
    ///  Gets or sets the workflow error logger.
    /// </summary>
    [Inject]
    private ILogger<CurrentActivityDialog> Logger { get; set; } = default!;

    #endregion dependencies

    #region properties

    /// <summary>
    ///  Gets or sets the detached HTML draft.
    /// </summary>
    private string? Accomplishment { get; set; }

    /// <summary>
    ///  Gets or sets the confirmed completion retained across refresh retries.
    /// </summary>
    private TimeEntry? CompletedEntry { get; set; }

    /// <summary>
    ///  Gets the editor control identity.
    /// </summary>
    private string EditorId { get; } = StringUtilities.CreateControlId();

    /// <summary>
    ///  Gets whether selection identifies a persisted WorkItem consistently.
    /// </summary>
    private bool HasValidSelection => this.Selection.WorkItem is { Id: > 0 } item &&
        item.Id == this.Selection.WorkItemId;

    /// <summary>
    ///  Gets or sets whether an awaited operation owns the controls.
    /// </summary>
    private bool IsBusy { get; set; }

    /// <summary>
    ///  Gets or sets the detached selection model; selecting never creates an entry.
    /// </summary>
    private TimeEntry Selection { get; set; } = new();

    /// <summary>
    ///  Gets or sets whether the modal displays Switch Step 2.
    /// </summary>
    private bool SelectingWork { get; set; }

    /// <summary>
    ///  Gets or sets the confirmed start retained across refresh retries.
    /// </summary>
    private TimeEntry? StartedEntry { get; set; }

    #endregion properties

    #region lifecycle

    /// <summary>
    ///  Copies optional HTML without mutating the caller's entry or WorkItem.
    /// </summary>
    /// <returns>The initialization task.</returns>
    protected override async Task OnInitializedAsync()
    {
        await base.OnInitializedAsync();
        this.Accomplishment = this.Entry.Accomplishment;
    }

    #endregion lifecycle

    #region event handlers

    /// <summary>
    ///  Dismisses an idle workflow without writing or undoing committed work.
    /// </summary>
    private void Cancel_OnClick()
    {
        if (!this.IsBusy) base.DialogSvc.Close();
    }

    /// <summary>
    ///  Receives the existing editor's selection notification.
    /// </summary>
    /// <param name="entry">The detached selection model.</param>
    private void Selection_OnChanged(TimeEntry entry)
    {
        if (!this.IsBusy && this.StartedEntry == null) this.Selection = entry;
    }

    /// <summary>
    ///  Starts selected work through the guarded domain workflow, then refreshes persisted state.
    /// </summary>
    /// <returns>The start and refresh task.</returns>
    private async Task Start_OnClick()
    {
        if (this.IsBusy || !this.HasValidSelection) return;
        this.IsBusy = true;
        try
        {
            var user = base.SessionService.User ?? throw new InvalidOperationException(FailureMessage);
            if (this.StartedEntry == null)
            {
                var saved = await base.TimeEntrySvc.StartWorkOnWorkItem(new TimeEntry
                {
                    WorkItemId = this.Selection.WorkItemId,
                    LaborerId = user.Id
                }, user);
                if (saved == null || saved.Id <= 0 || saved.WorkItemId != this.Selection.WorkItemId ||
                    saved.LaborerId != user.Id || saved.EndWork.HasValue || !saved.StartWork.HasValue)
                    throw new InvalidOperationException(FailureMessage);
                this.StartedEntry = saved;
            }
            await this.OnSaved.InvokeAsync(this.StartedEntry);
            base.DialogSvc.Close();
        }
        catch (Exception exception)
        {
            this.ReportFailure(exception);
        }
        finally
        {
            this.IsBusy = false;
        }
    }

    #endregion event handlers

    #region private

    /// <summary>
    ///  Completes once and retries only refresh after a confirmed write.
    /// </summary>
    /// <param name="submitForReview">Whether the associated item is submitted for review.</param>
    /// <param name="cancellationToken">Cancels before starting completion.</param>
    /// <returns>The completion and refresh task.</returns>
    private async Task CompleteAsync(bool submitForReview, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (this.IsBusy) return;
        this.IsBusy = true;
        try
        {
            var user = base.SessionService.User ?? throw new InvalidOperationException(FailureMessage);
            if (this.CompletedEntry == null)
            {
                var draft = new TimeEntry { Id = this.Entry.Id, Accomplishment = this.Accomplishment };
                var saved = await base.TimeEntrySvc.EndWorkOnWorkItem(draft, user.Username,
                    SubmitForReview: submitForReview, PreserveWorkItemStatus: true);
                if (saved == null || saved.Id <= 0 || saved.Id != this.Entry.Id || !saved.EndWork.HasValue)
                    throw new InvalidOperationException(FailureMessage);
                this.CompletedEntry = saved;
            }
            await this.OnSaved.InvokeAsync(this.CompletedEntry);
            if (this.SwitchActivity) this.SelectingWork = true;
            else base.DialogSvc.Close();
        }
        catch (Exception exception)
        {
            this.ReportFailure(exception);
        }
        finally
        {
            this.IsBusy = false;
        }
    }

    /// <summary>
    ///  Reports failure without discarding input, advancing, or closing the modal.
    /// </summary>
    /// <param name="exception">The failed operation.</param>
    private void ReportFailure(Exception exception)
    {
        this.Logger.LogWarning(exception, FailureMessage);
        base.NotificationSvc.Notify(NotificationSeverity.Error, FailureMessage);
    }

    #endregion private
}

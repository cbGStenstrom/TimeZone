using Microsoft.AspNetCore.Components;
using Radzen;
using TimeKeeper.App.Api.Services;
using TimeKeeper.App.Components.Dialogs;
using TimeKeeper.App.Models;
using TimeKeeper.App.Services.Interfaces;
using TimeKeeper.Domain.Models;
using TimeKeeper.Domain.Services.Interfaces;

namespace TimeKeeper.App.Components;

/// <summary>
///  Shows the activity actions popup for one activity and performs the chosen action.
/// </summary>
/// <remarks>
///  Starting work is delegated to the host through <see cref="OnStartActivity"/> because the Start
///  Work flow needs the host's time entry editor. Every action that changes data ends by invoking
///  <see cref="OnChanged"/> so the host can refresh its list.</remarks>
public partial class ActivityActionsMenu : ComponentBase
{
    #region constants

    /// <summary>
    ///  Describes an unsuccessful action.
    /// </summary>
    private const string FailureMessage = "Unable to complete the activity action. Retry the action to continue.";

    #endregion constants

    #region injected services

    /// <summary>
    ///  Gets or sets the shared Radzen dialog service.
    /// </summary>
    [Inject]
    private DialogService DialogSvc { get; set; } = default!;

    /// <summary>
    ///  Gets or sets the provider that decides which items apply.
    /// </summary>
    [Inject]
    private IActivityMenuItemProvider ItemProvider { get; set; } = default!;

    /// <summary>
    ///  Gets or sets the action failure logger.
    /// </summary>
    [Inject]
    private ILogger<ActivityActionsMenu> Logger { get; set; } = default!;


    /// <summary>
    ///  Gets or sets the notification service.
    /// </summary>
    [Inject]
    private NotificationService NotificationSvc { get; set; } = default!;

    /// <summary>
    ///  Gets or sets the signed-in user session.
    /// </summary>
    [Inject]
    private SessionService SessionSvc { get; set; } = default!;

    /// <summary>
    ///  Gets or sets the time entry service.
    /// </summary>
    [Inject]
    private ITimeEntryService TimeEntrySvc { get; set; } = default!;

    /// <summary>
    ///  Gets or sets the work item service.
    /// </summary>
    [Inject]
    private IWorkItemService WorkItemSvc { get; set; } = default!;

    #endregion injected services

    #region parameters

    /// <summary>
    ///  Gets or sets the time entry that is currently running, if any.
    /// </summary>
    [Parameter]
    public TimeEntry? ActiveTimeEntry { get; set; }

    /// <summary>
    ///  Gets or sets the callback invoked after an action changed data.
    /// </summary>
    [Parameter]
    public EventCallback OnChanged { get; set; }

    /// <summary>
    ///  Gets or sets the callback that starts work on an activity through the host's Start Work flow.
    /// </summary>
    [Parameter]
    public EventCallback<WorkItem> OnStartActivity { get; set; }

    /// <summary>
    ///  Gets or sets the activity the menu is for.
    /// </summary>
    [Parameter]
    public WorkItem? WorkItem { get; set; }

    #endregion parameters

    #region properties

    /// <summary>
    ///  Gets the items that apply to the activity.
    /// </summary>
    private IReadOnlyList<PopupMenuItem> Items => this.WorkItem == null
        ? []
        : this.ItemProvider.GetItems(this.WorkItem, this.RunningEntry?.WorkItemId);

    /// <summary>
    ///  Gets the running entry for this activity, or <see langword="null"/> when it is not running.
    /// </summary>
    private TimeEntry? RunningEntry => this.ActiveTimeEntry is { EndWork: null } active && this.WorkItem != null
        && active.WorkItemId == this.WorkItem.Id ? active : null;

    #endregion properties

    #region event handlers

    /// <summary>
    ///  Performs the action behind the selected item.
    /// </summary>
    /// <param name="item">
    ///  The selected item.</param>
    /// <returns>
    ///  A task that represents the asynchronous operation.</returns>
    private async Task Item_OnClick(PopupMenuItem item)
    {
        if (this.WorkItem == null) return;

        try
        {
            switch (item.Key)
            {
                case ActivityMenuKeys.StartActivity:
                    await this.OnStartActivity.InvokeAsync(this.WorkItem);
                    break;
                case ActivityMenuKeys.StopWork:
                    await this.StopWorkAsync(submitForReview: false);
                    break;
                case ActivityMenuKeys.SubmitPr:
                    await this.SubmitPrAsync();
                    break;
                case ActivityMenuKeys.Reactivate:
                    await this.ReactivateAsync();
                    break;
                case ActivityMenuKeys.ViewNotes:
                    await this.ViewNotesAsync();
                    break;
            }
        }
        catch (Exception exception)
        {
            this.Logger.LogWarning(exception, FailureMessage);
            this.NotificationSvc.Notify(NotificationSeverity.Error, FailureMessage);
        }
    }

    #endregion event handlers

    #region private

    /// <summary>
    ///  Asks for an accomplishment in a modal dialog.
    /// </summary>
    /// <param name="title">
    ///  The dialog title.</param>
    /// <param name="confirmText">
    ///  The confirm button text.</param>
    /// <param name="showEditor">
    ///  Whether the accomplishment editor is shown.</param>
    /// <returns>
    ///  The accomplishment, or <see langword="null"/> when the user cancelled.</returns>
    private async Task<string?> AskAccomplishmentAsync(string title, string confirmText, bool showEditor)
    {
        var parameters = new Dictionary<string, object>
        {
            [nameof(AccomplishmentEntryDialog.ConfirmText)] = confirmText,
            [nameof(AccomplishmentEntryDialog.ShowEditor)] = showEditor
        };

        var result = await this.DialogSvc.OpenAsync<AccomplishmentEntryDialog>(title, parameters,
            new DialogOptions { Draggable = true, Width = "50rem" });
        return result as string;
    }

    /// <summary>
    ///  Ends the running entry with the given accomplishment.
    /// </summary>
    /// <param name="running">
    ///  The running entry.</param>
    /// <param name="accomplishment">
    ///  The accomplishment to save on it.</param>
    /// <param name="submitForReview">
    ///  Whether the activity is submitted for review.</param>
    /// <returns>
    ///  A task that represents the asynchronous operation.</returns>
    private async Task EndRunningEntryAsync(TimeEntry running, string accomplishment, bool submitForReview)
    {
        var user = this.SessionSvc.User ?? throw new InvalidOperationException(FailureMessage);
        var draft = new TimeEntry { Id = running.Id, Accomplishment = accomplishment };
        var saved = await this.TimeEntrySvc.EndWorkOnWorkItem(draft, user.Username,
            SubmitForReview: submitForReview, PreserveWorkItemStatus: true);
        if (saved == null || !saved.EndWork.HasValue) throw new InvalidOperationException(FailureMessage);
    }

    /// <summary>
    ///  Sets the review state of the activity, changing its workflow step when it has the matching one.
    /// </summary>
    /// <param name="inReview">
    ///  <see langword="true"/> for In Review; <see langword="false"/> for In Progress.</param>
    /// <returns>
    ///  A task that represents the asynchronous operation.</returns>
    private async Task SetReviewStateAsync(bool inReview)
    {
        var user = this.SessionSvc.User ?? throw new InvalidOperationException(FailureMessage);
        if (!await this.WorkItemSvc.SetWorkItemReviewState(this.WorkItem!.Id, inReview, user.Username))
            throw new InvalidOperationException(FailureMessage);
    }

    /// <summary>
    ///  Prompts to start work or only set the status, then reactivates the activity.
    /// </summary>
    /// <returns>
    ///  A task that represents the asynchronous operation.</returns>
    private async Task ReactivateAsync()
    {
        bool? startWork = await this.DialogSvc.Confirm(
            "Do you want to start work on this activity or just set its status?",
            "Reactivate",
            new ConfirmOptions { OkButtonText = "Start Work", CancelButtonText = "Just Set Status" });

        // A dismissed dialog (no answer) changes nothing.
        if (startWork == null) return;

        await this.SetReviewStateAsync(inReview: false);
        await this.OnChanged.InvokeAsync();

        if (startWork == true)
        {
            await this.OnStartActivity.InvokeAsync(this.WorkItem!);
        }
    }

    /// <summary>
    ///  Stops the running activity after asking for an accomplishment.
    /// </summary>
    /// <param name="submitForReview">
    ///  Whether the activity is submitted for review.</param>
    /// <returns>
    ///  A task that represents the asynchronous operation.</returns>
    private async Task StopWorkAsync(bool submitForReview)
    {
        var running = this.RunningEntry;
        if (running == null) return;

        string? accomplishment = await this.AskAccomplishmentAsync(
            submitForReview ? "Submit PR" : "Stop Work",
            submitForReview ? "Submit PR" : "Stop Work",
            showEditor: true);
        if (accomplishment == null) return;

        await this.EndRunningEntryAsync(running, accomplishment, submitForReview);
        if (submitForReview) await this.SetReviewStateAsync(inReview: true);
        await this.OnChanged.InvokeAsync();
    }

    /// <summary>
    ///  Submits the activity for review; a running activity is stopped with an accomplishment.
    /// </summary>
    /// <returns>
    ///  A task that represents the asynchronous operation.</returns>
    private async Task SubmitPrAsync()
    {
        if (this.RunningEntry != null)
        {
            await this.StopWorkAsync(submitForReview: true);
            return;
        }

        string? result = await this.AskAccomplishmentAsync("Submit PR", "Submit PR", showEditor: false);
        if (result == null) return;

        await this.SetReviewStateAsync(inReview: true);
        await this.OnChanged.InvokeAsync();
    }

    /// <summary>
    ///  Shows every recorded accomplishment of the activity, newest first.
    /// </summary>
    /// <returns>
    ///  A task that represents the asynchronous operation.</returns>
    private async Task ViewNotesAsync()
    {
        int workItemId = this.WorkItem!.Id;
        var entries = await this.TimeEntrySvc.GetFilteredTimeEntries([e => e.WorkItemId == workItemId]);

        var notes = (entries ?? [])
            .Where(e => !string.IsNullOrWhiteSpace(e.Accomplishment))
            .OrderByDescending(e => e.StartWork)
            .Select(e => new MyDayActivityEntry
            {
                TimeEntryId = e.Id,
                StartWork = e.StartWork,
                EndWork = e.EndWork,
                Accomplishment = e.Accomplishment ?? string.Empty
            })
            .ToList();

        var parameters = new Dictionary<string, object?>
        {
            [nameof(YesterdayAccomplishmentsDialog.Entries)] = notes
        };
        await this.DialogSvc.OpenAsync<YesterdayAccomplishmentsDialog>(this.WorkItem.Title, parameters,
            new DialogOptions { Draggable = true });
    }

    #endregion private
}

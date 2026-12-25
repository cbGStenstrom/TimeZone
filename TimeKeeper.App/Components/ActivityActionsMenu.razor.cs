using Microsoft.AspNetCore.Components;
using Radzen;
using TimeKeeper.App.Api.Services;
using TimeKeeper.App.Components.Dialogs;
using TimeKeeper.App.Models;
using TimeKeeper.App.Services.Interfaces;
using TimeKeeper.Domain.Enums;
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

    /// <summary>
    ///  Describes an action that no longer applies to the activity.
    /// </summary>
    private const string UnavailableMessage = "That action is no longer available for this activity.";

    #endregion constants

    #region injected services

    /// <summary>
    ///  Gets or sets the shared Radzen dialog service.
    /// </summary>
    [Inject]
    private DialogService DialogSvc { get; set; } = default!;

    /// <summary>
    ///  Gets or sets the service that owns the item definitions and their visibility rules.
    /// </summary>
    [Inject]
    private IActivityMenuService MenuSvc { get; set; } = default!;

    /// <summary>
    ///  Gets or sets the Start Work launcher that carries a preset workflow step.
    /// </summary>
    [Inject]
    private IWorkLauncherService LauncherSvc { get; set; } = default!;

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
    private IReadOnlyList<PopupMenuItem> Items => this.Context == null
        ? []
        : this.MenuSvc.GetVisibleItems(this.Context)
            .Select(d => new PopupMenuItem { Key = d.Key, Text = d.Text, Icon = d.Icon })
            .ToList();

    /// <summary>
    ///  Gets the state the visibility rules are evaluated against, or <see langword="null"/> without an activity.
    /// </summary>
    private ActivityContext? Context => this.WorkItem == null
        ? null
        : new ActivityContext(this.WorkItem, this.RunningEntry != null);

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
        if (this.WorkItem == null || this.Context == null) return;

        try
        {
            // The rule is checked again because the state may have changed since the menu was built.
            if (!this.MenuSvc.IsAllowed(item.Key, this.Context))
            {
                this.NotificationSvc.Notify(NotificationSeverity.Warning, UnavailableMessage);
                await this.OnChanged.InvokeAsync();
                return;
            }

            switch (item.Key)
            {
                case ActivityMenuKeys.BeginWork:
                case ActivityMenuKeys.ResumeWork:
                case ActivityMenuKeys.Attend:
                case ActivityMenuKeys.TakeNow:
                    await this.OnStartActivity.InvokeAsync(this.WorkItem);
                    break;
                case ActivityMenuKeys.EndWork:
                case ActivityMenuKeys.Leave:
                    await this.StopWorkAsync();
                    break;
                case ActivityMenuKeys.SubmitPr:
                    await this.SubmitPrAsync();
                    break;
                case ActivityMenuKeys.SubmitPrAndEndWork:
                    await this.SubmitPrAndEndWorkAsync();
                    break;
                case ActivityMenuKeys.Reactivate:
                    await this.ReactivateAsync();
                    break;
                case ActivityMenuKeys.ReactivateAndBeginWork:
                    await this.ReactivateAndBeginWorkAsync();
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
    ///  Ends the running entry with the given accomplishment, and moves the activity to the
    ///  destination step in the same transaction.
    /// </summary>
    /// <param name="running">
    ///  The running entry.</param>
    /// <param name="accomplishment">
    ///  The accomplishment to save on it.</param>
    /// <param name="submitForReview">
    ///  Whether the activity is submitted for review.</param>
    /// <param name="destinationStepId">
    ///  The step the activity moves to, or <see langword="null"/> for no step change.</param>
    /// <returns>
    ///  A task that represents the asynchronous operation.</returns>
    private async Task EndRunningEntryAsync(TimeEntry running, string accomplishment, bool submitForReview, int? destinationStepId)
    {
        var user = this.SessionSvc.User ?? throw new InvalidOperationException(FailureMessage);
        var draft = new TimeEntry { Id = running.Id, Accomplishment = accomplishment, WorkflowStepId = destinationStepId };
        var saved = await this.TimeEntrySvc.EndWorkOnWorkItem(draft, user.Username,
            SubmitForReview: submitForReview, PreserveWorkItemStatus: true);
        if (saved == null || !saved.EndWork.HasValue) throw new InvalidOperationException(FailureMessage);
    }

    /// <summary>
    ///  Determines the step the activity moves to. Call this before changing anything so a
    ///  cancelled choice or a missing step leaves everything unchanged.
    /// </summary>
    /// <remarks>
    ///  The InReview destination is the first InReview step in workflow order. When several
    ///  InProgress steps exist the user chooses. A workflow without the role is reported with an
    ///  error notification.</remarks>
    /// <param name="role">
    ///  The role of the destination: InReview or InProgress.</param>
    /// <param name="title">
    ///  The title of the choice dialog.</param>
    /// <returns>
    ///  The step to move to, or <see langword="null"/> when the action must not proceed.</returns>
    private async Task<int?> ResolveDestinationAsync(WorkflowStepRole role, string title)
    {
        var candidates = await this.WorkItemSvc.GetWorkflowStepsByRole(this.WorkItem!.Id, role);

        if (candidates.Count == 0)
        {
            this.NotificationSvc.Notify(NotificationSeverity.Error,
                $"The workflow for this activity has no {role} step. Nothing was changed.");
            return null;
        }

        if (role == WorkflowStepRole.InReview || candidates.Count == 1) return candidates[0].Id;

        return await this.ChooseStepAsync(candidates, title);
    }
    /// <summary>
    ///  Sets the review state of the activity and moves it to the resolved destination step.
    /// </summary>
    /// <param name="inReview">
    ///  <see langword="true"/> for In Review; <see langword="false"/> for In Progress.</param>
    /// <param name="destinationStepId">
    ///  The resolved destination step, or <see langword="null"/> when there is none.</param>
    /// <returns>
    ///  A task that represents the asynchronous operation.</returns>
    private async Task SetReviewStateAsync(bool inReview, int? destinationStepId)
    {
        var user = this.SessionSvc.User ?? throw new InvalidOperationException(FailureMessage);
        if (!await this.WorkItemSvc.SetWorkItemReviewState(this.WorkItem!.Id, inReview, user.Username, destinationStepId))
            throw new InvalidOperationException(FailureMessage);
    }
    /// <summary>
    ///  Asks the user which of several workflow steps to move the activity to.
    /// </summary>
    /// <param name="steps">
    ///  The candidate steps.</param>
    /// <param name="title">
    ///  The dialog title.</param>
    /// <returns>
    ///  The chosen step identifier, or <see langword="null"/> when the user cancelled.</returns>
    private async Task<int?> ChooseStepAsync(IReadOnlyList<WorkflowStep> steps, string title)
    {
        var parameters = new Dictionary<string, object>
        {
            [nameof(StepChoiceDialog.Prompt)] = "Select the step to move this activity to.",
            [nameof(StepChoiceDialog.Steps)] = steps
        };

        var result = await this.DialogSvc.OpenAsync<StepChoiceDialog>(title, parameters,
            new DialogOptions { Draggable = true, Width = "30rem" });
        return result as int?;
    }

    /// <summary>
    ///  Moves the activity to an InProgress step.
    /// </summary>
    /// <returns>
    ///  A task that represents the asynchronous operation.</returns>
    private async Task ReactivateAsync()
    {
        int? destination = await this.ResolveDestinationAsync(WorkflowStepRole.InProgress, "Reactivate");
        if (destination == null) return;

        await this.SetReviewStateAsync(inReview: false, destination);
        await this.OnChanged.InvokeAsync();
    }

    /// <summary>
    ///  Starts work on the activity and moves it to an InProgress step in the same save, so a
    ///  cancelled prompt or Start Work dialog changes nothing.
    /// </summary>
    /// <returns>
    ///  A task that represents the asynchronous operation.</returns>
    private async Task ReactivateAndBeginWorkAsync()
    {
        int? destination = await this.ResolveDestinationAsync(WorkflowStepRole.InProgress, "Reactivate and Begin Work");
        if (destination == null) return;

        this.LauncherSvc.SetPendingStep(this.WorkItem!.Id, destination.Value);
        try
        {
            await this.OnStartActivity.InvokeAsync(this.WorkItem);
        }
        finally
        {
            this.LauncherSvc.ClearPendingStep();
        }
    }

    /// <summary>
    ///  Stops the running activity after asking for an accomplishment.
    /// </summary>
    /// <returns>
    ///  A task that represents the asynchronous operation.</returns>
    private async Task StopWorkAsync()
    {
        var running = this.RunningEntry;
        if (running == null) return;

        string? accomplishment = await this.AskAccomplishmentAsync("End Work", "End Work", showEditor: true);
        if (accomplishment == null) return;

        await this.EndRunningEntryAsync(running, accomplishment, submitForReview: false, destinationStepId: null);
        await this.OnChanged.InvokeAsync();
    }

    /// <summary>
    ///  Submits an activity that is not running for review by moving it to the first InReview step.
    /// </summary>
    /// <returns>
    ///  A task that represents the asynchronous operation.</returns>
    private async Task SubmitPrAsync()
    {
        // Resolved first so a missing step changes nothing.
        int? destination = await this.ResolveDestinationAsync(WorkflowStepRole.InReview, "Submit PR");
        if (destination == null) return;

        await this.SetReviewStateAsync(inReview: true, destination);
        await this.OnChanged.InvokeAsync();
    }

    /// <summary>
    ///  Asks for an accomplishment, then ends the running entry and moves the activity to the first
    ///  InReview step in one save. Cancelling the prompt changes nothing.
    /// </summary>
    /// <returns>
    ///  A task that represents the asynchronous operation.</returns>
    private async Task SubmitPrAndEndWorkAsync()
    {
        var running = this.RunningEntry;
        if (running == null) return;

        int? destination = await this.ResolveDestinationAsync(WorkflowStepRole.InReview, "Submit PR and End Work");
        if (destination == null) return;

        var parameters = new Dictionary<string, object>
        {
            [nameof(AccomplishmentEntryDialog.ConfirmText)] = "Submit PR and End Work",
            [nameof(AccomplishmentEntryDialog.InitialAccomplishment)] = running.Accomplishment ?? string.Empty
        };
        var accomplishment = await this.DialogSvc.OpenAsync<AccomplishmentEntryDialog>("Submit PR and End Work", parameters,
            new DialogOptions { Draggable = true, Width = "50rem" }) as string;
        if (accomplishment == null) return;

        await this.EndRunningEntryAsync(running, accomplishment, submitForReview: true, destination);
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

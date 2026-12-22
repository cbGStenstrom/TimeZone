using Microsoft.AspNetCore.Components;
using Radzen;
using System.Linq.Expressions;
using TimeKeeper.App.Api.Enums;
using TimeKeeper.App.Components.Dialogs;
using TimeKeeper.App.Components.Pages;
using TimeKeeper.App.Models;
using TimeKeeper.App.Services.Interfaces;
using TimeKeeper.App.Shared.Layout;
using TimeKeeper.Domain.Models;

namespace TimeKeeper.App.Pages;

public partial class MyDayPage : CbPageBase
{
    #region constants

    /// <summary>
    ///  Describes the missing identity prerequisite for the scoped accomplishments query.
    /// </summary>
    private const string MissingLaborerMessage = "Cannot load yesterday accomplishments without a current laborer.";

    #endregion constants

    #region parameters

    [CascadingParameter(Name ="Layout")]
    private AppLayout AppLayout { get; set; } = default!;

    #endregion parameters

    #region dependencies

    [Inject]
    private ContextMenuService ContextMenuSvc { get; set; } = default!;


    /// <summary>
    ///  Gets or sets the logger for unavailable session identity.
    /// </summary>
    [Inject]
    private ILogger<MyDayPage> Logger { get; set; } = default!;

    /// <summary>
    ///  Gets or sets the service used to launch work items.
    /// </summary>
    /// <remarks>
    ///  Provided by dependency injection.</remarks>
    [Inject]
    public IWorkLauncherService WorkLauncherSvc { get; set; } = default!;

    #endregion dependencies

    #region data

    /// <summary>
    ///  Loads the current laborer's previous-workday entries and prepares ordered summaries.
    /// </summary>
    /// <remarks>
    ///  Uses a half-open UTC interval derived from separate local midnights.</remarks>
    /// <returns>
    ///  A task that represents the asynchronous operation.</returns>
    private async Task LoadYesterdayEntries()
    {
        this.YesterdayWorkday = YesterdayAccomplishmentsSummaryBuilder.GetPreviousWorkday(DateTime.Today);
        var user = base.SessionService.User;
        if (user == null)
        {
            this.Logger.LogWarning(MissingLaborerMessage);
            this.YesterdayActivities = [];
            return;
        }

        var filter = YesterdayAccomplishmentsSummaryBuilder.CreateFilter(this.YesterdayWorkday, user.Id);
        var entries = await base.TimeEntrySvc.GetFilteredTimeEntries([filter]);
        this.YesterdayActivities = YesterdayAccomplishmentsSummaryBuilder.Build(entries ?? []);
    }

    #endregion data

    #region properties

    /// <summary>
    ///  Gets or sets the active time entry.
    /// </summary>
    /// <remarks>
    ///  Hides the inherited ActiveTimeEntry member.</remarks>
    new TimeEntry? ActiveTimeEntry { get; set; }

    /// <summary>
    ///  Gets or sets the date label text.
    /// </summary>
    /// <remarks>
    ///  Initialized to the current local date formatted as "dddd, dd MMMM yyyy".</remarks>
    string DateLabel { get; set; } = DateTime.Now.ToString("dddd, dd MMMM yyyy");

    /// <summary>
    ///  Gets or sets the time entry editor dialog.  
    /// </summary>
    TimeEntryEditorDialog? dlgTimeEntryEditor { get; set; }

    /// <summary>
    ///  Gets or sets the collection of recent activity summaries.
    /// </summary>
    List<MyDayActivitySummary> RecentActivities { get; set; } = [];

    List<MyDayActivitySummary> ReviewActivities { get; set; } = [];

    /// <summary>
    ///  Gets or sets the collection of activity summaries recorded for the previous day.
    /// </summary>
    List<MyDayActivitySummary> YesterdayActivities { get; set; } = [];

    /// <summary>
    ///  Gets or sets the selected local workday.
    /// </summary>
    private DateTime YesterdayWorkday { get; set; }

    #endregion properties

    #region lifecycle

    /// <summary>
    ///  Initializes the session contract and loads the MyDay modules.
    /// </summary>
    /// <returns>The initialization task.</returns>
    protected override async Task OnInitializedAsync()
    {
        await base.OnInitializedAsync();
        this.ActiveTimeEntry = await base.TimeEntrySvc.GetActiveTimeEntry();
        await this.LoadYesterdayEntries();
        await LoadRecentActivities();
        await LoadReviewActivities();
    }

    #endregion lifecycle

    #region event handlers

    /// <summary>
    ///  Opens the single-screen Stop modal without modifying current work.
    /// </summary>
    /// <param name="timeEntry">The active entry.</param>
    /// <returns>The modal lifetime task.</returns>
    private async Task CurrentActivity_OnStop(TimeEntry? timeEntry)
    {
        await this.OpenCurrentActivityDialog(timeEntry, false);
    }

    /// <summary>
    ///  Opens the two-step Switch modal without modifying current work.
    /// </summary>
    /// <param name="timeEntry">The active entry.</param>
    /// <returns>The modal lifetime task.</returns>
    private async Task CurrentActivity_OnSwitch(TimeEntry? timeEntry)
    {
        await this.OpenCurrentActivityDialog(timeEntry, true);
    }

    /// <summary>
    ///  Resumes work for the specified activity summary by starting the work flow for its work item.
    /// </summary>
    /// <param name="summary">
    ///  The activity summary that contains the work item to resume.</param>
    /// <returns>
    ///  A task that represents the asynchronous operation.</returns>
    async Task ResumeWork_Click(MyDayActivitySummary summary)
    {
        await WorkLauncherSvc.StartWork(
            summary.WorkItem,
            dlgTimeEntryEditor!,
            SessionService!.User!,
            DialogSvc!,
            EventCallback.Factory.Create<TimeEntry>(this, TimeEntry_OnSaved)
        );
    }

    /// <summary>
    ///  Refreshes the page after an activity action changed data.
    /// </summary>
    /// <returns>
    ///  A task that represents the asynchronous operation.</returns>
    async Task Activity_OnChanged()
    {
        await this.TimeEntry_OnSaved(null!);
    }

    /// <summary>
    ///  Refreshes summary data after a time entry is saved.
    /// </summary>
    /// <remarks>
    ///  Updates the active time entry, reloads yesterday's entries, and requests a UI re-render.
    /// </remarks>
    /// <param name="entry">
    ///  Time entry that was saved.</param>
    /// <returns>
    ///  A task that represents the asynchronous refresh operation.</returns>
    async Task TimeEntry_OnSaved(TimeEntry entry)
    {
        // WHAT: Refresh the active time entry.
        // WHY: Because the user may have edited the active time entry, and we want to reflect
        // that change in the summary.
        this.ActiveTimeEntry = await TimeEntrySvc.GetActiveTimeEntry();

        // WHAT: Refresh yesterday's activities
        // WHY: Because the user may have edited an entry from yesterday, and we want to reflect
        //  that change in the summary.
        await this.LoadYesterdayEntries();

        // WHAT: Refresh recent activities 
        // WHY: Because the user may have edited an entry from the last seven days, and we want to
        //  reflect that change in the summary.
        await this.LoadRecentActivities();
        await this.LoadReviewActivities();

        // WHAT: Refresh the layout and request a UI re-render. This will update the Footer component
        //  to reflect the current active time entry.
        await AppLayout.Refresh();
        await this.InvokeAsync(this.StateHasChanged);
    }

    /// <summary>
    ///  Navigates to the work item history page for the specified activity summary.
    /// </summary>
    /// <param name="summary">
    ///  Contains the work item identifier used to build the history route.</param>
    /// <returns>
    ///  A task that represents the asynchronous navigation operation.</returns>
    async Task ViewHistory_Click(MyDayActivitySummary summary)
    {
        NavigationMgr?.NavigateTo($"/WorkItemHistory/{summary.WorkItemId}");
    }

    #endregion event handlers

    #region methods

    private async Task LoadReviewActivities()
    {
        var workItems = await WorkItemSvc!.GetFilteredWorkItems([w => w.IsInReview]);
        if (workItems.Count == 0)
        {
            ReviewActivities = [];
            return;
        }

        var workItemIds = workItems.Select(w => w.Id).ToArray();
        var entries = await TimeEntrySvc!.GetFilteredTimeEntries(
            [e => workItemIds.Contains(e.WorkItemId)]);
        var lastWorkedByItem = entries.GroupBy(e => e.WorkItemId)
            .ToDictionary(g => g.Key, g => g.Max(e => e.EndWork ?? e.StartWork) ?? DateTime.MinValue);

        ReviewActivities = [.. workItems.Select(w => new MyDayActivitySummary
        {
            WorkItem = w,
            LastWorked = lastWorkedByItem.GetValueOrDefault(w.Id, DateTime.MinValue)
        }).OrderByDescending(a => a.LastWorked).ThenBy(a => a.WorkItemId)];
    }

    /// <summary>
    ///  Loads recent activity summaries from time entries created in the last seven days, grouped 
    ///  by work item and ordered by most recent work.
    /// </summary>
    /// <remarks>
    ///  Populates `RecentActivities` with up to five work-item summaries, including total hours
    ///  worked, first start time, and last end time. Entries without an associated work item are 
    ///  excluded.</remarks>
    /// <returns>
    ///  A task that represents the asynchronous operation.</returns>
    private async Task LoadRecentActivities()
    {
        DateTime start = DateTime.Today.AddDays(-7);

        var filter = new List<Expression<Func<DataAccess.Entities.TimeEntry, bool>>> { e => e.CreatedDate >= start };

        IEnumerable<TimeEntry> entries = await base.TimeEntrySvc!.GetFilteredTimeEntries(filter) ?? [];

        RecentActivities = [.. entries
                .Where(e => e.WorkItem != null)
                .GroupBy(e => e.WorkItemId)
                .Select(g => { 
                    WorkItem workItem = g.First().WorkItem!;
                    return new MyDayActivitySummary {
                        WorkItem = workItem,
                        TotalHoursWorked = g.LastOrDefault()?.HoursWorked ?? 0,
                        FirstWorked = g.Min(t => t.StartWork) ?? DateTime.MinValue,
                        LastWorked = g.Max(t => t.EndWork) ?? DateTime.MinValue,
                        Entries = g.Select(t => new MyDayActivityEntry {
                            Accomplishment = t.Accomplishment ?? "No notes recorded for this range.",
                            HoursWorked = t.HoursWorked,
                            StartWork = t.StartWork,
                            EndWork = t.EndWork
                        }).ToList()
                    };
                })
                .OrderByDescending(a => a.LastWorked)
                .Take(5)];
    }

    /// <summary>
    ///  Opens the time entry editor for an existing time entry and initializes the edit callback.   
    /// </summary>
    /// <param name="activeEntry">
    ///  The existing time entry to open for editing.</param>
    /// <returns>
    ///  A task that represents the asynchronous operation.</returns>
    async Task OpenExistingTimeEntry(TimeEntry activeEntry)
    {
        if (dlgTimeEntryEditor == null)
        {
            return;
        }

        var callback = EventCallback.Factory.Create<TimeEntry>(this, TimeEntry_OnSaved);

        await dlgTimeEntryEditor.Open(
            activeEntry,
            $"Edit Work - {activeEntry.WorkItem?.DisplayIdentifier}",
            callback,
            TimeEntrySaveActions.ContinueLater);
    }

    /// <summary>
    /// Opens the time entry editor to start work on the specified work item.
    /// </summary>
    /// <param name="workItem">The work item to associate with the new start-work time entry.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    async Task OpenStartWorkDialog(WorkItem workItem)
    {
        if (dlgTimeEntryEditor == null)
        {
            return;
        }

        TimeEntry model = new()
        {
            LaborerId = this.SessionService!.User!.Id,
            WorkItemId = workItem.Id,
            WorkItem = workItem,
            StartWork = DateTime.Now
        };

        var callback = EventCallback.Factory.Create<TimeEntry>(this, TimeEntry_OnSaved);

        await dlgTimeEntryEditor.Open(model, $"Start Work - {workItem.DisplayIdentifier}", callback, TimeEntrySaveActions.StartWork);
    }

    /// <summary>
    ///  Sets the end time of the active time entry to the current local time and persists the update 
    ///  for the current user.
    /// </summary>
    /// <param name="activeEntry">
    ///  The active time entry to stop and update.</param>
    /// <returns>
    ///  A task that represents the asynchronous operation.</returns>
    async Task StopActiveTimeEntry(TimeEntry activeEntry)
    {
        activeEntry.EndWork = DateTime.Now;
        await this.TimeEntrySvc!.UpdateTimeEntry(activeEntry, this.SessionService!.User!);
    }

    #endregion methods

    #region private

    /// <summary>
    ///  Opens the workflow modal with dismissal disabled during persistence.
    /// </summary>
    /// <param name="entry">The current entry.</param>
    /// <param name="switchActivity">Whether to select replacement work after completion.</param>
    /// <param name="cancellationToken">Cancels before opening the modal.</param>
    /// <returns>The modal lifetime task.</returns>
    private async Task OpenCurrentActivityDialog(TimeEntry? entry, bool switchActivity,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (entry == null) return;


        string title = switchActivity ? "Switch Activity" : "Stop Activity";
        var parameters = new Dictionary<string, object?> {
                             [nameof(CurrentActivityDialog.Entry)] = entry,
                             [nameof(CurrentActivityDialog.SwitchActivity)] = switchActivity,
                             [nameof(CurrentActivityDialog.OnSaved)] = EventCallback.Factory.Create<TimeEntry>(this, this.TimeEntry_OnSaved)
                         };
        var options    = new DialogOptions() {
                             Width = "56rem",
                             ShowClose = false,
                             CloseDialogOnEsc = false,
                             CloseDialogOnOverlayClick = false
                         };

        await base.DialogSvc.OpenAsync<CurrentActivityDialog>(title, parameters, options);
    }

    #endregion private
}

using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using Radzen;
using System.Linq.Expressions;
using TimeKeeper.App.Api.Models;
using TimeKeeper.App.Components.Pages;
using TimeKeeper.Domain.Services.Interfaces;
using TimeKeeper.Domain.Utilities;

namespace TimeKeeper.App.Pages
{
    public partial class DashboardPage : CbPageBase
    {

        #region injected services

        [Inject]
        public DialogService DialogService { get; set; }

        [Inject]
        public IJSRuntime JSRuntime { get; set; }

        [Inject]
        public IWorkItemService? WorkItemSvc { get; set; }


        [Inject]
        public ITimeEntryService? TimeEntrySvc { get; set; }

        #endregion injected services

        #region parameters
        #endregion parameters

        #region properties

        /// <summary>
        /// Gets/Sets the label expressing the selected Date range.
        /// </summary>
        String DateLabel { get; set; } = string.Empty;

        /// <summary>
        /// Gets/Sets the date that represents the upper bounds of any date range lookups
        /// </summary>
        DateOnly DateRangeEnd { get; set; }

        /// <summary>
        /// Gets/Sets the date that represents the lower bounds of any date range lookups
        /// </summary>
        DateOnly DateRangeStart { get; set; }

        /// <summary>
        ///  Gets or sets a value indicating whether the right sidepanel is currently expanded.
        /// </summary>
        bool PanelIsExpanded = false;

        /// <summary>
        /// Gets/Sets the first date selected in the date picker.
        /// </summary>
        DateTime StartDate { get; set; } = DateTime.Today;

        /// <summary>
        /// Gets/Sets the last date selected in the date picker.
        /// </summary>
        DateTime EndDate { get; set; } = DateTime.Today;

        int SelectedWorkItemId { get; set; }

        /// <summary>
        /// Gets/Sets the collection of TimeEntries associated with a selected WorkItem
        /// </summary>
        IEnumerable<Domain.Models.TimeEntry>? TimeEntries { get; set; }

        #endregion properties

        #region events
        #endregion events

        #region data

        /// <summary>
        ///  Asynchronously loads the time entry history for a specified work item within the current 
        ///  date range.
        /// </summary>
        /// <remarks>
        ///  The date range is determined by the current values of the DateRangeStart and DateRangeEnd 
        ///  properties. Only time entries created within this range are included.
        /// </remarks>
        /// <param name="workitemId">
        ///  The unique identifier of the work item for which to retrieve time entry history.
        /// </param>
        /// <returns>
        ///  A task that represents the asynchronous operation.
        /// </returns>
        async Task LoadWorkitemHistoryForDateRange(long workitemId)
        {
            DateTime startDate = this.DateRangeStart.ToDateTime(new TimeOnly(0, 0, 0));
            DateTime endDate   = this.DateRangeEnd.ToDateTime(new TimeOnly(23, 59, 59));

            List<Expression<Func<TimeKeeper.DataAccess.Entities.TimeEntry, bool>>> filter = [];
            filter.Add(e => e.WorkItemId == workitemId && e.CreatedDate >= startDate && e.CreatedDate <= endDate);

            this.TimeEntries = await TimeEntrySvc!.GetFilteredTimeEntries(filter) ?? [];
        }

        #endregion data

        #region lifecycle

        protected override async Task OnInitializedAsync()
        {
            this.ApplyRange(DashboardDateRanges.Today(DateOnly.FromDateTime(DateTime.Today)));
        }

        protected override void OnAfterRender(bool firstRender)
        {
            base.OnAfterRender(firstRender);
        }

        #endregion lifecycle

        #region event handlers

        void DatePicker_OnChange()
        {
            DateOnly start = this.StartDate.ToDateOnly();
            DateOnly end   = this.EndDate.ToDateOnly();

            // A reversed pair is swapped so the range is always valid.
            this.ApplyRange(start <= end ? (start, end) : (end, start));
        }

        void LastWeekButton_OnClick()
        {
            this.ApplyRange(DashboardDateRanges.LastWeek(DateOnly.FromDateTime(DateTime.Today)));
        }

        void ThisWeekButton_OnClick()
        {
            this.ApplyRange(DashboardDateRanges.ThisWeek(DateOnly.FromDateTime(DateTime.Today)));
        }

        void TodayButton_OnClick()
        {
            this.ApplyRange(DashboardDateRanges.Today(DateOnly.FromDateTime(DateTime.Today)));
        }

        async void WorkSummary_OnItemClick(int workitemId)
        {
            this.SelectedWorkItemId = workitemId;
            this.PanelIsExpanded    = true;

            base.StateHasChanged();
        }

        #endregion event handlers

        #region private

        async Task OpenSummaryDialog()
        {
            DialogSettings settings = new DialogSettings
            {
                Height = "300px",
                Width = "300px"
            };

            DialogOptions options = new DialogOptions
            {
                Resizable = false,
                Draggable = false,
                //Resize = OnResize,
                //Drag = OnDrag,
                Width = settings != null ? settings.Width : "700px",
                Height = settings != null ? settings.Height : "512px",
                Left = settings != null ? settings.Left : null,
                Top = settings != null ? settings.Top : null
            };

            await base.DialogSvc!.OpenAsync<WorkItemHistoryPage>("Title", null, options);
        }

        /// <summary>
        ///  Sets the date range, the pickers and the header label.
        /// </summary>
        /// <param name="range">The inclusive local date range.</param>
        void ApplyRange((DateOnly Start, DateOnly End) range)
        {
            this.DateRangeStart = range.Start;
            this.DateRangeEnd   = range.End;
            this.StartDate      = range.Start.ToDateTime(TimeOnly.MinValue);
            this.EndDate        = range.End.ToDateTime(TimeOnly.MinValue);

            this.DateLabel = range.Start == range.End
                ? $"{range.Start:dddd, dd MMMM yyyy}"
                : $"{range.Start:dddd, dd MMMM yyyy} -- {range.End:dddd, dd MMMM yyyy}";
        }

        #endregion private

        #region public
        #endregion public
    }
}

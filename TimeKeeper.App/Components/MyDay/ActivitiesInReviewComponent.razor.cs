using Microsoft.AspNetCore.Components;
using TimeKeeper.App.Models;

namespace TimeKeeper.App.Components.MyDay;

public partial class ActivitiesInReviewComponent : ComponentBase
{
    [Parameter]
    public List<MyDayActivitySummary> Activities { get; set; } = [];

    [Parameter]
    public EventCallback<MyDayActivitySummary> OnResumeWorkClicked { get; set; }

    [Parameter]
    public EventCallback<MyDayActivitySummary> OnViewHistoryClicked { get; set; }

    /// <summary>
    ///  Gets or sets the time entry that is currently running, if any.
    /// </summary>
    [Parameter]
    public TimeKeeper.Domain.Models.TimeEntry? ActiveTimeEntry { get; set; }

    /// <summary>
    ///  Gets or sets the callback invoked after an activity action changed data.
    /// </summary>
    [Parameter]
    public EventCallback OnActivityChanged { get; set; }
}

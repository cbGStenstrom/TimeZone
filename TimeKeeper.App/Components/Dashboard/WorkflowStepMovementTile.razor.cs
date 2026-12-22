using Microsoft.AspNetCore.Components;
using TimeKeeper.Domain.Services.Interfaces;

namespace TimeKeeper.App.Components.Dashboard;

/// <summary>
///  A tile counting activities of one type whose most recent step change inside the date range
///  landed on one workflow step.
/// </summary>
public partial class WorkflowStepMovementTile : ComponentBase
{
    #region parameters

    /// <summary>
    ///  Gets or sets the activity type name, for example <c>Feature</c>.
    /// </summary>
    [Parameter]
    public string ActivityType { get; set; } = "";

    /// <summary>
    ///  Gets or sets the last local date of the range.
    /// </summary>
    [Parameter]
    public DateOnly DateRangeEnd { get; set; }

    /// <summary>
    ///  Gets or sets the first local date of the range.
    /// </summary>
    [Parameter]
    public DateOnly DateRangeStart { get; set; }

    /// <summary>
    ///  Gets or sets the Material icon name.
    /// </summary>
    [Parameter]
    public string Icon { get; set; } = "swap_horiz";

    /// <summary>
    ///  Gets or sets the workflow step name, for example <c>In Review</c>.
    /// </summary>
    [Parameter]
    public string StepName { get; set; } = "";

    #endregion parameters

    #region dependencies

    /// <summary>
    ///  Gets or sets the dashboard insight service.
    /// </summary>
    [Inject]
    public IDashboardInsightService InsightSvc { get; set; } = default!;

    #endregion dependencies

    #region properties

    /// <summary>
    ///  Gets or sets the number of matching activities, or null while loading.
    /// </summary>
    private int? Count { get; set; }

    /// <summary>
    ///  Gets the subtitle.
    /// </summary>
    private string Subtitle => this.Count == 1 ? "activity moved" : "activities moved";

    /// <summary>
    ///  Gets the tile label.
    /// </summary>
    private string Title => $"{this.ActivityType} / {this.StepName}";

    /// <summary>
    ///  Gets the displayed value.
    /// </summary>
    private string Value => this.Count?.ToString() ?? "-";

    #endregion properties

    #region lifecycle

    /// <inheritdoc />
    protected override async Task OnParametersSetAsync()
    {
        await base.OnParametersSetAsync();

        this.Count = await this.InsightSvc.GetStepMovementCountAsync(this.DateRangeStart, this.DateRangeEnd,
                                                                     this.ActivityType, this.StepName);
    }

    #endregion lifecycle
}

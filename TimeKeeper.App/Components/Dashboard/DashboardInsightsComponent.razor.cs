using Microsoft.AspNetCore.Components;
using TimeKeeper.Domain.Models.DTOs;
using TimeKeeper.Domain.Services.Interfaces;

namespace TimeKeeper.App.Components.Dashboard;

/// <summary>
///  Lays out the dashboard insight tiles for a local date range.
/// </summary>
public partial class DashboardInsightsComponent : ComponentBase
{
    #region parameters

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
    ///  Gets or sets the loaded at-work insights.
    /// </summary>
    private DashboardTimeInsightDto? Insight { get; set; }

    /// <summary>
    ///  Gets a value indicating whether the daily average is shown (ranges over one day only).
    /// </summary>
    private bool ShowDailyAverage => this.Insight != null && this.DateRangeEnd > this.DateRangeStart;

    #endregion properties

    #region lifecycle

    /// <inheritdoc />
    protected override async Task OnParametersSetAsync()
    {
        await base.OnParametersSetAsync();

        this.Insight = await this.InsightSvc.GetTimeInsightsAsync(this.DateRangeStart, this.DateRangeEnd);
    }

    #endregion lifecycle
}

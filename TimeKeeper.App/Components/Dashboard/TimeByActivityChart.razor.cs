using Microsoft.AspNetCore.Components;
using TimeKeeper.Domain.Models.DTOs;

namespace TimeKeeper.App.Components.Dashboard;

/// <summary>
///  A stacked column chart of at-work time per activity per day, with a legend of totals.
/// </summary>
public partial class TimeByActivityChart : ComponentBase
{
    #region constants

    /// <summary>
    ///  The number of themed series colors.
    /// </summary>
    private const int ThemedSeriesCount = 6;

    #endregion constants

    #region parameters

    /// <summary>
    ///  Gets or sets the insights to chart.
    /// </summary>
    [Parameter]
    public DashboardTimeInsightDto? Insight { get; set; }

    #endregion parameters

    #region public

    /// <summary>
    ///  Formats an axis value in hours.
    /// </summary>
    /// <param name="value">The axis value.</param>
    /// <returns>The label.</returns>
    public static string FormatHours(object value) => $"{Convert.ToDouble(value):0.##}h";

    #endregion public

    #region private

    /// <summary>
    ///  Gets the CSS variable used to fill a series; this keeps colors in the design tokens.
    /// </summary>
    /// <param name="series">The series.</param>
    /// <returns>The fill.</returns>
    private string GetFill(DashboardActivitySeriesDto series) => $"var({this.GetToken(series)})";

    /// <summary>
    ///  Gets the chart points, one per day.
    /// </summary>
    /// <param name="series">The series.</param>
    /// <returns>The points.</returns>
    private List<ChartPoint> GetPoints(DashboardActivitySeriesDto series)
    {
        List<DateOnly> days = this.Insight?.Days ?? [];
        return [.. days.Select((day, index) => new ChartPoint(day.ToString("ddd MMM d"),
                                                              series.DailyMinutes[index] / 60.0))];
    }

    /// <summary>
    ///  Gets the 1-based palette position of a series.
    /// </summary>
    /// <param name="series">The series.</param>
    /// <returns>The position.</returns>
    private int GetSeriesNumber(DashboardActivitySeriesDto series)
        => (this.Insight!.Series.IndexOf(series) % ThemedSeriesCount) + 1;

    /// <summary>
    ///  Gets the legend swatch CSS class.
    /// </summary>
    /// <param name="series">The series.</param>
    /// <returns>The class name.</returns>
    private string GetSwatchClass(DashboardActivitySeriesDto series)
        => series.IsOther ? "cb-series-other" : $"cb-series-{this.GetSeriesNumber(series)}";

    /// <summary>
    ///  Gets the design token name for a series.
    /// </summary>
    /// <param name="series">The series.</param>
    /// <returns>The token name.</returns>
    private string GetToken(DashboardActivitySeriesDto series)
        => series.IsOther ? "--chart-series-other" : $"--chart-series-{this.GetSeriesNumber(series)}";

    #endregion private

    #region nested types

    /// <summary>
    ///  One chart value.
    /// </summary>
    /// <param name="Label">The day label.</param>
    /// <param name="Hours">The hours.</param>
    public record ChartPoint(string Label, double Hours);

    #endregion nested types
}

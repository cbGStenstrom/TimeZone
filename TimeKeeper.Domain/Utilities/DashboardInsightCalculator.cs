using TimeKeeper.Domain.Models.DTOs;

namespace TimeKeeper.Domain.Utilities;

/// <summary>
///  Pure calculations behind the dashboard insights.
/// </summary>
public static class DashboardInsightCalculator
{
    #region constants

    /// <summary>
    ///  The number of activities shown individually in the chart before the rest are grouped.
    /// </summary>
    public const int MaxChartSeries = 6;

    /// <summary>
    ///  The name of the series grouping the smaller activities.
    /// </summary>
    public const string OtherSeriesName = "Other";

    #endregion constants

    #region public

    /// <summary>
    ///  Builds the insights from the per-day, per-activity time slices.
    /// </summary>
    /// <param name="slices">The at-work slices inside the range.</param>
    /// <param name="startDate">The first local date.</param>
    /// <param name="endDate">The last local date.</param>
    /// <returns>The insights.</returns>
    public static DashboardTimeInsightDto Build(IEnumerable<DashboardTimeSliceDto> slices, DateOnly startDate,
                                                DateOnly endDate)
    {
        List<DashboardTimeSliceDto> rows = [.. slices];
        List<DateOnly> days = GetDays(startDate, endDate);
        int total = rows.Sum(r => r.Minutes);
        int activeDays = rows.Select(r => r.Date).Distinct().Count();

        return new DashboardTimeInsightDto
        {
            Days = days,
            TotalMinutes = total,
            ActiveDayCount = activeDays,
            DailyAverageMinutes = activeDays == 0 ? 0 : (int)Math.Round((double)total / activeDays,
                                                                       MidpointRounding.AwayFromZero),
            Series = BuildSeries(rows, days)
        };
    }

    /// <summary>
    ///  Formats minutes as hours and minutes, for example <c>8h 36m</c>, <c>8h</c> or <c>45m</c>.
    /// </summary>
    /// <param name="minutes">The minutes.</param>
    /// <returns>The text.</returns>
    public static string FormatDuration(int minutes)
    {
        int hours = minutes / 60;
        int remainder = minutes % 60;

        if (hours == 0) return $"{remainder}m";
        return remainder == 0 ? $"{hours}h" : $"{hours}h {remainder}m";
    }

    /// <summary>
    ///  Lists every date from <paramref name="startDate"/> to <paramref name="endDate"/> inclusive.
    /// </summary>
    /// <param name="startDate">The first date.</param>
    /// <param name="endDate">The last date.</param>
    /// <returns>The dates; empty when the range is reversed.</returns>
    public static List<DateOnly> GetDays(DateOnly startDate, DateOnly endDate)
    {
        List<DateOnly> days = [];
        for (DateOnly day = startDate; day <= endDate; day = day.AddDays(1)) days.Add(day);
        return days;
    }

    #endregion public

    #region private

    /// <summary>
    ///  Builds the top activity series plus an "Other" series.
    /// </summary>
    /// <param name="rows">The slices.</param>
    /// <param name="days">The days of the range.</param>
    /// <returns>The series.</returns>
    private static List<DashboardActivitySeriesDto> BuildSeries(List<DashboardTimeSliceDto> rows, List<DateOnly> days)
    {
        var ranked = rows.GroupBy(r => r.WorkItemId)
                         .Select(g => new { g.Key, Name = g.First().Name, Total = g.Sum(x => x.Minutes) })
                         .OrderByDescending(g => g.Total).ThenBy(g => g.Name, StringComparer.OrdinalIgnoreCase)
                         .ThenBy(g => g.Key)
                         .ToList();

        List<DashboardActivitySeriesDto> series = [.. ranked.Take(MaxChartSeries).Select(g => CreateSeries(
            g.Name, false, days, rows.Where(r => r.WorkItemId == g.Key).ToList()))];

        HashSet<int> shown = [.. ranked.Take(MaxChartSeries).Select(g => g.Key)];
        List<DashboardTimeSliceDto> rest = [.. rows.Where(r => !shown.Contains(r.WorkItemId))];
        if (rest.Count > 0) series.Add(CreateSeries(OtherSeriesName, true, days, rest));

        return series;
    }

    /// <summary>
    ///  Creates a series with one value per day.
    /// </summary>
    /// <param name="name">The series name.</param>
    /// <param name="isOther">Whether this is the grouped series.</param>
    /// <param name="days">The days of the range.</param>
    /// <param name="rows">The slices that belong to the series.</param>
    /// <returns>The series.</returns>
    private static DashboardActivitySeriesDto CreateSeries(string name, bool isOther, List<DateOnly> days,
                                                           List<DashboardTimeSliceDto> rows)
    {
        List<int> daily = [.. days.Select(d => rows.Where(r => r.Date == d).Sum(r => r.Minutes))];
        return new DashboardActivitySeriesDto
        {
            Name = name,
            IsOther = isOther,
            DailyMinutes = daily,
            TotalMinutes = daily.Sum()
        };
    }

    #endregion private
}

namespace TimeKeeper.Domain.Models.DTOs;

/// <summary>
///  Contains the "at work" time insights for a local date range.
/// </summary>
public class DashboardTimeInsightDto
{
    #region properties

    /// <summary>
    ///  Gets or sets the number of days in the range that have at-work time entries.
    /// </summary>
    public int ActiveDayCount { get; set; }

    /// <summary>
    ///  Gets or sets the average at-work minutes per active day, rounded to the minute.
    /// </summary>
    public int DailyAverageMinutes { get; set; }

    /// <summary>
    ///  Gets or sets every local calendar day in the range, oldest first.
    /// </summary>
    public List<DateOnly> Days { get; set; } = [];

    /// <summary>
    ///  Gets or sets the stacked series, largest first, with "Other" last when present.
    /// </summary>
    public List<DashboardActivitySeriesDto> Series { get; set; } = [];

    /// <summary>
    ///  Gets or sets the total at-work minutes in the range.
    /// </summary>
    public int TotalMinutes { get; set; }

    #endregion properties
}

/// <summary>
///  Contains the minutes per day for one stacked chart series.
/// </summary>
public class DashboardActivitySeriesDto
{
    #region properties

    /// <summary>
    ///  Gets or sets the minutes for each entry of <see cref="DashboardTimeInsightDto.Days"/>.
    /// </summary>
    public List<int> DailyMinutes { get; set; } = [];

    /// <summary>
    ///  Gets or sets a value indicating whether this series groups the smaller activities.
    /// </summary>
    public bool IsOther { get; set; }

    /// <summary>
    ///  Gets or sets the display name.
    /// </summary>
    public string Name { get; set; } = "";

    /// <summary>
    ///  Gets or sets the total minutes across the range.
    /// </summary>
    public int TotalMinutes { get; set; }

    #endregion properties
}

/// <summary>
///  Contains at-work minutes for one activity on one local day.
/// </summary>
/// <param name="Date">The local day the entry started.</param>
/// <param name="WorkItemId">The activity identifier.</param>
/// <param name="Name">The activity display name.</param>
/// <param name="Minutes">The elapsed minutes.</param>
public record DashboardTimeSliceDto(DateOnly Date, int WorkItemId, string Name, int Minutes);

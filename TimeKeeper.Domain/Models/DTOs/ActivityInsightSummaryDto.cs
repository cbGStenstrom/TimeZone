namespace TimeKeeper.Domain.Models.DTOs;

/// <summary>
///  Pure-data summary of time entries used as the language model input. Contains no entities.
/// </summary>
/// <remarks>
///  All durations are precise minutes. Rounding is a presentation concern.
/// </remarks>
public class ActivityInsightSummaryDto
{
    #region properties

    /// <summary>
    ///  Gets or sets the capped accomplishments. Empty unless accomplishments are included.
    /// </summary>
    public List<ActivityInsightAccomplishmentDto> Accomplishments { get; set; } = [];

    /// <summary>
    ///  Gets or sets the number of local days with real work recorded.
    /// </summary>
    public int ActiveDayCount { get; set; } = 0;

    /// <summary>
    ///  Gets or sets the minutes recorded against billable work items.
    /// </summary>
    public int BillableMinutes { get; set; } = 0;

    /// <summary>
    ///  Gets or sets the per-day totals, ordered by date.
    /// </summary>
    public List<ActivityInsightDailyTotalDto> DailyTotals { get; set; } = [];

    /// <summary>
    ///  Gets or sets the inclusive end date of the summarized range.
    /// </summary>
    public DateOnly EndDate { get; set; }

    /// <summary>
    ///  Gets or sets the number of time entries in the range.
    /// </summary>
    public int EntryCount { get; set; } = 0;

    /// <summary>
    ///  Gets or sets the minutes recorded against non-billable work items.
    /// </summary>
    public int NonBillableMinutes { get; set; } = 0;

    /// <summary>
    ///  Gets or sets the minutes recorded against PTO and holiday activities.
    /// </summary>
    public int NonWorkMinutes { get; set; } = 0;

    /// <summary>
    ///  Gets or sets the number of entries that have not been stopped.
    /// </summary>
    public int OpenEntryCount { get; set; } = 0;

    /// <summary>
    ///  Gets or sets the per-project minutes, largest first.
    /// </summary>
    public List<ActivityInsightProjectTotalDto> ProjectTotals { get; set; } = [];

    /// <summary>
    ///  Gets or sets the inclusive start date of the summarized range.
    /// </summary>
    public DateOnly StartDate { get; set; }

    /// <summary>
    ///  Gets or sets the capped list of work items with the most minutes.
    /// </summary>
    public List<ActivityInsightWorkItemDto> TopWorkItems { get; set; } = [];

    /// <summary>
    ///  Gets or sets the total recorded minutes, including time away.
    /// </summary>
    public int TotalMinutes { get; set; } = 0;

    #endregion properties
}
namespace TimeKeeper.Domain.Models.DTOs;

/// <summary>
///  Contains the precise minutes recorded for a single local calendar day.
/// </summary>
public class ActivityInsightDailyTotalDto
{
    #region properties

    /// <summary>
    ///  Gets or sets the local calendar date.
    /// </summary>
    public DateOnly Date { get; set; }

    /// <summary>
    ///  Gets or sets the minutes recorded against all activities, including time away.
    /// </summary>
    public int TotalMinutes { get; set; } = 0;

    /// <summary>
    ///  Gets or sets the minutes recorded against real work, excluding PTO and holiday activities.
    /// </summary>
    public int WorkMinutes { get; set; } = 0;

    #endregion properties
}
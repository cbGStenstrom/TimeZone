namespace TimeKeeper.Domain.Models.DTOs;

/// <summary>
///  Daily stand-up notes covering the previous workday and today.
/// </summary>
public class ActivityInsightStandUpDto
{
    #region properties

    /// <summary>
    ///  Gets or sets the previous workday, or null when none was found.
    /// </summary>
    public DateOnly? PreviousWorkday { get; set; }

    /// <summary>
    ///  Gets or sets the notes describing what was done on the previous workday.
    /// </summary>
    public List<string> PreviousWorkdayNotes { get; set; } = [];

    /// <summary>
    ///  Gets or sets the notes describing the plan for today.
    /// </summary>
    public List<string> TodayNotes { get; set; } = [];

    #endregion properties
}
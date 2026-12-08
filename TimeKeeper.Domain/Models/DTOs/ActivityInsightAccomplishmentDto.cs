namespace TimeKeeper.Domain.Models.DTOs;

/// <summary>
///  Contains a free-text accomplishment. Only populated when the user opts in.
/// </summary>
public class ActivityInsightAccomplishmentDto
{
    #region properties

    /// <summary>
    ///  Gets or sets the activity number of the associated work item.
    /// </summary>
    public string? ActivityNumber { get; set; }

    /// <summary>
    ///  Gets or sets the local date of the time entry.
    /// </summary>
    public DateOnly Date { get; set; }

    /// <summary>
    ///  Gets or sets the project key of the associated work item.
    /// </summary>
    public string? ProjectKey { get; set; }

    /// <summary>
    ///  Gets or sets the accomplishment text.
    /// </summary>
    public string Text { get; set; } = string.Empty;

    #endregion properties
}
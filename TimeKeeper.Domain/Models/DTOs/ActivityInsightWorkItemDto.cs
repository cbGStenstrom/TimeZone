namespace TimeKeeper.Domain.Models.DTOs;

/// <summary>
///  Contains the identity, status and precise minutes of a work item sent to the language model.
/// </summary>
public class ActivityInsightWorkItemDto
{
    #region properties

    /// <summary>
    ///  Gets or sets the activity number as stored, including leading zeroes.
    /// </summary>
    public string? ActivityNumber { get; set; }

    /// <summary>
    ///  Gets or sets whether the work item is billable.
    /// </summary>
    public bool IsBillable { get; set; } = true;

    /// <summary>
    ///  Gets or sets whether the work item is in review.
    /// </summary>
    public bool IsInReview { get; set; } = false;

    /// <summary>
    ///  Gets or sets whether the work item is open.
    /// </summary>
    public bool IsOpen { get; set; } = true;

    /// <summary>
    ///  Gets or sets the minutes worked in the summarized range.
    /// </summary>
    public int Minutes { get; set; } = 0;

    /// <summary>
    ///  Gets or sets the project key.
    /// </summary>
    public string? ProjectKey { get; set; }

    /// <summary>
    ///  Gets or sets the work item title.
    /// </summary>
    public string Title { get; set; } = string.Empty;

    #endregion properties
}
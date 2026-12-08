namespace TimeKeeper.Domain.Models.DTOs;

/// <summary>
///  Represents a single insight returned by the language model.
/// </summary>
public class ActivityInsightItemDto
{
    #region properties

    /// <summary>
    ///  Gets or sets the insight category.
    /// </summary>
    public string Category { get; set; } = string.Empty;

    /// <summary>
    ///  Gets or sets the insight detail.
    /// </summary>
    public string Detail { get; set; } = string.Empty;

    /// <summary>
    ///  Gets or sets the severity (for example info, warning).
    /// </summary>
    public string Severity { get; set; } = string.Empty;

    /// <summary>
    ///  Gets or sets the insight title.
    /// </summary>
    public string Title { get; set; } = string.Empty;

    #endregion properties
}
namespace TimeKeeper.Domain.Models.DTOs;

/// <summary>
///  Result returned to callers of the activity insight service.
/// </summary>
/// <remarks>
///  Failures never throw. <see cref="Success"/> is false and <see cref="ErrorMessage"/> is
///  populated so the UI can degrade gracefully.
/// </remarks>
public class ActivityInsightResultDto
{
    #region properties

    /// <summary>
    ///  Gets or sets the failure message, or null on success.
    /// </summary>
    public string? ErrorMessage { get; set; }

    /// <summary>
    ///  Gets or sets the UTC time the result was generated.
    /// </summary>
    public DateTime GeneratedUtc { get; set; }

    /// <summary>
    ///  Gets or sets the one-line headline.
    /// </summary>
    public string Headline { get; set; } = string.Empty;

    /// <summary>
    ///  Gets or sets the insights.
    /// </summary>
    public List<ActivityInsightItemDto> Insights { get; set; } = [];

    /// <summary>
    ///  Gets or sets the model that produced the result.
    /// </summary>
    public string Model { get; set; } = string.Empty;

    /// <summary>
    ///  Gets or sets the recommendations.
    /// </summary>
    public List<string> Recommendations { get; set; } = [];

    /// <summary>
    ///  Gets or sets the stand-up notes, or null when not requested.
    /// </summary>
    public ActivityInsightStandUpDto? StandUp { get; set; }

    /// <summary>
    ///  Gets or sets whether the result was generated successfully.
    /// </summary>
    public bool Success { get; set; } = false;

    #endregion properties
}
namespace TimeKeeper.Domain.Models.DTOs;

/// <summary>
///  Contains the precise minutes worked for a single project.
/// </summary>
public class ActivityInsightProjectTotalDto
{
    #region properties

    /// <summary>
    ///  Gets or sets the total minutes worked for the project.
    /// </summary>
    public int Minutes { get; set; } = 0;

    /// <summary>
    ///  Gets or sets the project key.
    /// </summary>
    public string? ProjectKey { get; set; }

    #endregion properties
}
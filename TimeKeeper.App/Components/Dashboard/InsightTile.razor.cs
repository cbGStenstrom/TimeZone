using Microsoft.AspNetCore.Components;

namespace TimeKeeper.App.Components.Dashboard;

/// <summary>
///  A dashboard tile showing one headline value with its label.
/// </summary>
public partial class InsightTile : ComponentBase
{
    #region parameters

    /// <summary>
    ///  Gets or sets the Material icon name.
    /// </summary>
    [Parameter]
    public string Icon { get; set; } = "insights";

    /// <summary>
    ///  Gets or sets the optional secondary line.
    /// </summary>
    [Parameter]
    public string? Subtitle { get; set; }

    /// <summary>
    ///  Gets or sets the tile label.
    /// </summary>
    [Parameter]
    public string Title { get; set; } = "";

    /// <summary>
    ///  Gets or sets the headline value.
    /// </summary>
    [Parameter]
    public string Value { get; set; } = "";

    #endregion parameters
}

namespace TimeKeeper.App.Models;

/// <summary>
///  Describes a single entry of a popup menu without any knowledge of what it acts on.
/// </summary>
public class PopupMenuItem
{
    #region properties

    /// <summary>
    ///  Gets or sets the icon name shown beside the text.
    /// </summary>
    public string? Icon { get; set; }

    /// <summary>
    ///  Gets or sets whether the item can be selected.
    /// </summary>
    public bool IsEnabled { get; set; } = true;

    /// <summary>
    ///  Gets or sets whether the item is displayed.
    /// </summary>
    public bool IsVisible { get; set; } = true;

    /// <summary>
    ///  Gets or sets the identifier the consumer uses to recognize the item.
    /// </summary>
    public string Key { get; set; } = string.Empty;

    /// <summary>
    ///  Gets or sets the display text.
    /// </summary>
    public string Text { get; set; } = string.Empty;

    #endregion properties
}

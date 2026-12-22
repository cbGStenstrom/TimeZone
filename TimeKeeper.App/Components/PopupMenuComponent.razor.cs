using Microsoft.AspNetCore.Components;
using TimeKeeper.App.Models;

namespace TimeKeeper.App.Components;

/// <summary>
///  Renders a vertical-ellipsis popup menu of consumer-supplied items.
/// </summary>
/// <remarks>
///  Contains no knowledge of what the items act on; the consumer decides which items exist and
///  handles <see cref="OnItemClick"/>.</remarks>
public partial class PopupMenuComponent : ComponentBase
{
    #region parameters

    /// <summary>
    ///  Gets or sets the tooltip of the ellipsis button.
    /// </summary>
    [Parameter]
    public string ButtonTitle { get; set; } = "Actions";

    /// <summary>
    ///  Gets or sets the items to offer.
    /// </summary>
    [Parameter]
    public IReadOnlyList<PopupMenuItem> Items { get; set; } = [];

    /// <summary>
    ///  Gets or sets the callback invoked with the item the user selected.
    /// </summary>
    [Parameter]
    public EventCallback<PopupMenuItem> OnItemClick { get; set; }

    #endregion parameters

    #region properties

    /// <summary>
    ///  Gets the items that are currently visible.
    /// </summary>
    private List<PopupMenuItem> VisibleItems => [.. this.Items.Where(item => item.IsVisible)];

    #endregion properties

    #region event handlers

    /// <summary>
    ///  Forwards the selected item to the consumer.
    /// </summary>
    /// <param name="item">
    ///  The selected item.</param>
    /// <returns>
    ///  A task that represents the asynchronous operation.</returns>
    private async Task Item_OnClick(PopupMenuItem item)
    {
        if (this.OnItemClick.HasDelegate)
        {
            await this.OnItemClick.InvokeAsync(item);
        }
    }

    #endregion event handlers
}

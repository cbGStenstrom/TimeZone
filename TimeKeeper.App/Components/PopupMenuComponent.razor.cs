using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Radzen;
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

    #region injected services

    /// <summary>
    ///  Gets or sets the service that renders the menu at the application root, outside any
    ///  scrolling container such as a grid.
    /// </summary>
    [Inject]
    private ContextMenuService ContextMenuSvc { get; set; } = default!;

    #endregion injected services

    #region event handlers

    /// <summary>
    ///  Opens the menu next to the ellipsis button.
    /// </summary>
    /// <param name="args">
    ///  The click arguments that locate the menu.</param>
    private void btnMenu_OnClick(MouseEventArgs args)
    {
        var contextItems = this.VisibleItems.Select(item => new ContextMenuItem
        {
            Text = item.Text,
            Value = item.Key,
            Icon = item.Icon,
            Disabled = !item.IsEnabled
        });

        this.ContextMenuSvc.Open(args, contextItems, menuArgs => this.Item_OnClick(menuArgs.Value as string));
    }

    /// <summary>
    ///  Closes the menu and forwards the selected item to the consumer.
    /// </summary>
    /// <param name="key">
    ///  The key of the selected item.</param>
    private void Item_OnClick(string? key)
    {
        this.ContextMenuSvc.Close();

        var item = this.VisibleItems.FirstOrDefault(i => i.Key == key);
        if (item != null && this.OnItemClick.HasDelegate)
        {
            _ = this.InvokeAsync(() => this.OnItemClick.InvokeAsync(item));
        }
    }

    #endregion event handlers
}

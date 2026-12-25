using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Radzen.Blazor;

namespace TimeKeeper.App.Tests.Components;

/// <summary>
///  Helpers for tests that drive the popup menu, which renders its items through the root-level
///  <see cref="RadzenContextMenu"/> rather than inline.
/// </summary>
internal static class PopupMenuTestHelper
{
    /// <summary>
    ///  Opens the popup at the given position among the popup buttons rendered by the host.
    /// </summary>
    public static void OpenPopup<T>(this IRenderedComponent<T> host, int index = 0) where T : IComponent =>
        host.FindAll(".tz-popup-menu-button")[index].Click();

    /// <summary>
    ///  Gets the menu entries that are currently open.
    /// </summary>
    public static IReadOnlyList<IElement> PopupLinks(this IRenderedComponent<RadzenContextMenu> contextMenu) =>
        contextMenu.WaitForElements(".rz-navigation-item-link");

    /// <summary>
    ///  Clicks the open menu entry whose text contains the supplied text.
    /// </summary>
    public static void ClickPopupItem(this IRenderedComponent<RadzenContextMenu> contextMenu, string text) =>
        contextMenu.PopupLinks().Single(l => l.TextContent.Contains(text)).Click();
}

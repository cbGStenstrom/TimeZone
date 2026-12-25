using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Radzen;
using Radzen.Blazor;
using TimeKeeper.App.Components;
using TimeKeeper.App.Models;
using Xunit;

namespace TimeKeeper.App.Tests.Components;

public class PopupMenuComponentTests
{
    private static BunitContext CreateContext()
    {
        var context = new BunitContext();
        context.Services.AddScoped<DialogService>();
        context.Services.AddScoped<ContextMenuService>();
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        return context;
    }

    [Fact]
    public void PopupOffersSuppliedVisibleItemsAndRaisesClick()
    {
        using var context = CreateContext();
        var contextMenu = context.Render<RadzenContextMenu>();
        PopupMenuItem? clicked = null;
        PopupMenuItem[] items =
        [
            new() { Key = "a", Text = "Alpha" },
            new() { Key = "b", Text = "Beta", IsVisible = false }
        ];

        var component = context.Render<PopupMenuComponent>(p => p
            .Add(c => c.Items, items)
            .Add(c => c.OnItemClick, (PopupMenuItem i) => clicked = i));
        component.Find(".tz-popup-menu-button").Click();

        Assert.Contains("Alpha", contextMenu.Markup);
        Assert.DoesNotContain("Beta", contextMenu.Markup);
        contextMenu.FindAll(".rz-navigation-item-link").Single(l => l.TextContent.Contains("Alpha")).Click();
        Assert.Equal("a", clicked?.Key);
    }

    [Fact]
    public void PopupCanBeReopenedAfterAnItemWasChosen()
    {
        using var context = CreateContext();
        var contextMenu = context.Render<RadzenContextMenu>();
        var component = context.Render<PopupMenuComponent>(p => p
            .Add(c => c.Items, [new PopupMenuItem { Key = "a", Text = "Alpha" }]));

        component.OpenPopup();
        contextMenu.ClickPopupItem("Alpha");
        component.OpenPopup();

        Assert.Contains("Alpha", contextMenu.Markup);
    }

    [Fact]
    public void PopupRendersNothingWithoutVisibleItems()
    {
        using var context = CreateContext();

        var component = context.Render<PopupMenuComponent>();

        Assert.Empty(component.FindAll(".tz-popup-menu-button"));
    }
}

using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Radzen;
using TimeKeeper.App.Components;
using TimeKeeper.App.Models;
using Xunit;

namespace TimeKeeper.App.Tests.Components;

public class PopupMenuComponentTests
{
    [Fact]
    public void PopupRendersSuppliedVisibleItemsAndRaisesClick()
    {
        using var context = new BunitContext();
        context.Services.AddScoped<DialogService>();
        context.Services.AddScoped<ContextMenuService>();
        context.JSInterop.SetupModule("Radzen.createMenu", _ => true);
        PopupMenuItem? clicked = null;
        PopupMenuItem[] items =
        [
            new() { Key = "a", Text = "Alpha" },
            new() { Key = "b", Text = "Beta", IsVisible = false }
        ];

        var component = context.Render<PopupMenuComponent>(p => p
            .Add(c => c.Items, items)
            .Add(c => c.OnItemClick, (PopupMenuItem i) => clicked = i));

        Assert.Contains("Alpha", component.Markup);
        Assert.DoesNotContain("Beta", component.Markup);
        component.FindAll(".rz-navigation-item-link").Single(l => l.TextContent.Contains("Alpha")).Click();
        Assert.Equal("a", clicked?.Key);
    }

    [Fact]
    public void PopupRendersNothingWithoutVisibleItems()
    {
        using var context = new BunitContext();
        context.Services.AddScoped<DialogService>();
        context.Services.AddScoped<ContextMenuService>();
        context.JSInterop.SetupModule("Radzen.createMenu", _ => true);

        var component = context.Render<PopupMenuComponent>();

        Assert.Empty(component.FindAll(".tz-popup-menu"));
    }
}

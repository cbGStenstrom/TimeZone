using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Radzen;
using TimeKeeper.App.Components;
using TimeKeeper.App.Models;
using TimeKeeper.App.Services;
using TimeKeeper.Domain.Models;
using Xunit;

namespace TimeKeeper.App.Tests.Components;

public class PopupMenuAndProviderTests
{
    private static WorkItem Item(string type, bool inReview = false, string? step = null) => new()
    {
        Id = 7,
        Title = "T",
        Type = new WorkItemType { Name = type },
        IsInReview = inReview,
        WorkflowStep = step == null ? null : new WorkflowStep { Name = step }
    };

    private static string[] Keys(WorkItem item, int? running = null) =>
        [.. new ActivityMenuItemProvider().GetItems(item, running).Where(i => i.IsVisible).Select(i => i.Key)];

    [Fact]
    public void ViewNotesAndStartAreAlwaysOfferedWhenNotRunning()
    {
        Assert.Equal([ActivityMenuKeys.StartActivity, ActivityMenuKeys.ViewNotes], Keys(Item("Meeting")));
    }

    [Fact]
    public void RunningActivityOffersStopWorkInsteadOfStart()
    {
        var keys = Keys(Item("Meeting"), 7);
        Assert.Contains(ActivityMenuKeys.StopWork, keys);
        Assert.DoesNotContain(ActivityMenuKeys.StartActivity, keys);
        Assert.DoesNotContain(ActivityMenuKeys.StopWork, Keys(Item("Meeting"), 8));
    }

    [Theory]
    [InlineData(true, null)]
    [InlineData(false, "In Review")]
    [InlineData(false, "in review")]
    public void CodeActivitiesInReviewOfferSubmitPrAndReactivate(bool flag, string? step)
    {
        var keys = Keys(Item("Bugfix", flag, step));
        Assert.Contains(ActivityMenuKeys.SubmitPr, keys);
        Assert.Contains(ActivityMenuKeys.Reactivate, keys);
    }

    [Theory]
    [InlineData("Bugfix", false, "In Progress")]
    [InlineData("Meeting", true, "In Review")]
    public void ReviewActionsAreHiddenForNonReviewOrNonCodeActivities(string type, bool flag, string step)
    {
        var keys = Keys(Item(type, flag, step));
        Assert.DoesNotContain(ActivityMenuKeys.SubmitPr, keys);
        Assert.DoesNotContain(ActivityMenuKeys.Reactivate, keys);
    }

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

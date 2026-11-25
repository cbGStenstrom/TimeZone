using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using TimeKeeper.App.Components.Dialogs;
using TimeKeeper.App.Components.MyDay;
using TimeKeeper.App.Pages;
using TimeKeeper.App.Services.Interfaces;
using TimeKeeper.App.Shared.Layout;
using TimeKeeper.Domain.Models;
using Xunit;
using Fixture = TimeKeeper.App.Tests.Components.Dialogs.CurrentActivityDialogTests.WorkflowFixture;

namespace TimeKeeper.App.Tests.Components.MyDay;

public class MyDayCurrentActivityIntegrationTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void PageOpensCorrectModeAndCancelPreservesActualActiveEntry(bool switching, bool complete)
    {
        using var fixture = new Fixture();
        var page = RenderPage(fixture);
        page.FindAll("button").Single(button => button.TextContent.Contains(switching ? "Switch" : "Stop Activity")).Click();
        Assert.Equal(switching, fixture.Host.FindComponent<CurrentActivityDialog>().Instance.SwitchActivity);
        if (complete)
        {
            fixture.Button("Submit As PR").Click();
            page.WaitForAssertion(() => Assert.Null(page.FindComponent<CurrentActivityCardComponent>().Instance.ActiveTimeEntry));
            Assert.NotNull(fixture.Completed!.EndWork);
            Assert.True(fixture.Completed.WorkItem!.IsInReview);
            if (switching)
            {
                Assert.Single(fixture.Host.FindComponents<CurrentActivityDialog>());
                fixture.Button("Cancel").Click();
            }
        }
        else
        {
            fixture.Button("Cancel").Click();
            Assert.Same(fixture.Original, page.FindComponent<CurrentActivityCardComponent>().Instance.ActiveTimeEntry);
            Assert.Null(fixture.Original.EndWork);
            Assert.Equal(0, fixture.Completions);
        }
        fixture.Host.WaitForAssertion(() => Assert.Empty(fixture.Host.FindComponents<CurrentActivityDialog>()));
        Assert.Equal(0, fixture.Starts);
        Assert.Equal("http://localhost/", fixture.Context.Services.GetRequiredService<NavigationManager>().Uri);
    }

    [Fact]
    public async Task SwitchRefreshesUnderlyingCardWhileOpenAndThenDisplaysPersistedReplacement()
    {
        using var fixture = new Fixture();
        var page = RenderPage(fixture);
        int initialReads = fixture.ActiveReads;
        page.FindAll("button").Single(button => button.TextContent.Contains("Switch")).Click();
        fixture.Button("Next").Click();
        page.WaitForAssertion(() => Assert.Null(page.FindComponent<CurrentActivityCardComponent>().Instance.ActiveTimeEntry));
        Assert.Single(fixture.Host.FindComponents<CurrentActivityDialog>());
        Assert.True(fixture.ActiveReads >= initialReads + 2);
        Assert.Equal(0, fixture.Starts);
        await fixture.Select(new WorkItem { Id = 8 });
        fixture.Button("Start Work").Click();
        page.WaitForAssertion(() => Assert.Same(fixture.Active, page.FindComponent<CurrentActivityCardComponent>().Instance.ActiveTimeEntry));
        Assert.Contains("Replacement work", page.Markup);
        Assert.DoesNotContain("Original work", page.FindComponent<CurrentActivityCardComponent>().Markup);
        Assert.Equal(1, fixture.Completions);
        Assert.Equal(1, fixture.Starts);
        Assert.Equal("http://localhost/", fixture.Context.Services.GetRequiredService<NavigationManager>().Uri);
    }

    [Fact]
    public void CompletionFailureDoesNotReplaceCardAndRefreshRetryDoesNotCompleteTwice()
    {
        using var fixture = new Fixture { CompletionFailure = "throw" };
        var page = RenderPage(fixture);
        page.FindAll("button").Single(button => button.TextContent.Contains("Switch")).Click();
        fixture.Button("Next").Click();
        Assert.Same(fixture.Original, page.FindComponent<CurrentActivityCardComponent>().Instance.ActiveTimeEntry);
        fixture.CompletionFailure = null;
        fixture.FailRefresh = true;
        fixture.Button("Next").Click();
        Assert.Equal(2, fixture.Completions);
        fixture.FailRefresh = false;
        fixture.Button("Next").Click();
        Assert.Equal(2, fixture.Completions);
        page.WaitForAssertion(() => Assert.Null(page.FindComponent<CurrentActivityCardComponent>().Instance.ActiveTimeEntry));
        Assert.True(fixture.Button("Start Work").HasAttribute("disabled"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CompletionReloadsActualActiveStateInsteadOfAssumingNoActiveEntry(bool switching)
    {
        using var fixture = new Fixture();
        fixture.ActiveAfterCompletion = new TimeEntry { Id = 77, WorkItemId = 11, StartWork = DateTime.UtcNow,
            WorkItem = new() { Id = 11, Title = "Concurrently started", Project = new() } };
        var page = RenderPage(fixture);
        page.FindAll("button").Single(button => button.TextContent.Contains(switching ? "Switch" : "Stop Activity")).Click();
        fixture.Button(switching ? "Next" : "Stop").Click();
        page.WaitForAssertion(() => Assert.Same(fixture.ActiveAfterCompletion,
            page.FindComponent<CurrentActivityCardComponent>().Instance.ActiveTimeEntry));
        Assert.Contains("Concurrently started", page.FindComponent<CurrentActivityCardComponent>().Markup);
    }

    [Fact]
    public async Task FailedStartKeepsCompletedCardStateAndDoesNotCloseSwitch()
    {
        using var fixture = new Fixture { StartFailure = "throw" };
        var page = RenderPage(fixture);
        page.FindAll("button").Single(button => button.TextContent.Contains("Switch")).Click();
        fixture.Button("Next").Click();
        await fixture.Select(new WorkItem { Id = 8 });
        fixture.Button("Start Work").Click();
        Assert.Null(page.FindComponent<CurrentActivityCardComponent>().Instance.ActiveTimeEntry);
        Assert.Single(fixture.Host.FindComponents<CurrentActivityDialog>());
        Assert.NotNull(fixture.Completed!.EndWork);
    }

    private static IRenderedComponent<CascadingValue<AppLayout>> RenderPage(Fixture fixture)
    {
        var layout = fixture.Context.Render<MyDayYesterdayIntegrationTests.RefreshLayout>();
        return fixture.Context.Render<CascadingValue<AppLayout>>(parameters => parameters
            .Add(component => component.Name, "Layout")
            .Add(component => component.Value, layout.Instance)
            .AddChildContent<MyDayPage>());
    }
}

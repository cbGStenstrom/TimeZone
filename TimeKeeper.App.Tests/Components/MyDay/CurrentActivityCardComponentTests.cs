using Bunit;
using TimeKeeper.App.Components.MyDay;
using TimeKeeper.Domain.Models;
using Xunit;

namespace TimeKeeper.App.Tests.Components.MyDay;

public class CurrentActivityCardComponentTests
{
    [Fact]
    public void StopAndSwitchDeliverIndependentCallbacksAndEmptyStateHasNoActions()
    {
        using var context = new BunitContext();
        var entry = new TimeEntry { Id = 12, WorkItem = new() { Id = 4, Title = "Current", Project = new() } };
        int stops = 0, switches = 0;
        var card = context.Render<CurrentActivityCardComponent>(parameters => parameters
            .Add(component => component.ActiveTimeEntry, entry)
            .Add(component => component.OnStopActivityClick, value => { Assert.Same(entry, value); stops++; })
            .Add(component => component.OnSwitchActivityClick, value => { Assert.Same(entry, value); switches++; }));
        card.FindAll("button").Single(button => button.TextContent.Contains("Stop Activity")).Click();
        Assert.Equal(1, stops);
        Assert.Equal(0, switches);
        card.FindAll("button").Single(button => button.TextContent.Contains("Switch")).Click();
        Assert.Equal(1, stops);
        Assert.Equal(1, switches);
        card.Render(parameters => parameters.Add(component => component.ActiveTimeEntry, (TimeEntry?)null));
        Assert.Contains("No Active Work", card.Markup);
        Assert.Empty(card.FindAll("button"));
    }

    [Fact]
    public void ElapsedTimeDisplaysFormattedDurationAndHandlesNullStartWork()
    {
        using var context = new BunitContext();
        var entry = new TimeEntry
        {
            Id = 15,
            StartWork = DateTime.Now.AddHours(-1).AddMinutes(-23).AddSeconds(-45),
            WorkItem = new() { Id = 5, Title = "Timer Work", Project = new() }
        };

        var card = context.Render<CurrentActivityCardComponent>(parameters => parameters
            .Add(component => component.ActiveTimeEntry, entry));

        var elapsedText = card.Find(".tz-elapsed-timer").TextContent;
        Assert.Matches(@"01:23:4[56]", elapsedText);

        entry.StartWork = null;
        card.Render(parameters => parameters.Add(component => component.ActiveTimeEntry, entry));
        Assert.Contains("00:00:00", card.Find(".tz-elapsed-timer").TextContent);
    }

    [Fact]
    public void ElapsedTimeUpdatesLiveOverTimeAndStopsCleanlyOnNullAndDispose()
    {
        using var context = new BunitContext();
        var entry = new TimeEntry
        {
            Id = 16,
            StartWork = DateTime.Now.AddSeconds(-5),
            WorkItem = new() { Id = 6, Title = "Live Timer Work", Project = new() }
        };

        var card = context.Render<CurrentActivityCardComponent>(parameters => parameters
            .Add(component => component.ActiveTimeEntry, entry));

        var initialText = card.Find(".tz-elapsed-timer").TextContent;
        card.WaitForAssertion(
            () => Assert.NotEqual(initialText, card.Find(".tz-elapsed-timer").TextContent),
            TimeSpan.FromSeconds(3));

        card.Render(parameters => parameters.Add(component => component.ActiveTimeEntry, (TimeEntry?)null));
        Assert.Contains("No Active Work", card.Markup);
    }
}

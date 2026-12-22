using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Radzen;
using Radzen.Blazor;
using TimeKeeper.App.Components.MyDay;
using TimeKeeper.App.Models;
using Xunit;

namespace TimeKeeper.App.Tests.Components.MyDay;

public class ContinueWorkingComponentTests
{
    [Fact]
    public void ActivitiesRenderMetadataAndResumeMenuParameters()
    {
        using (var context = new BunitContext())
        {
            context.Services.AddScoped<DialogService>();
            ActivityMenuTestServices.Register(context.Services);
            context.Services.AddScoped<ContextMenuService>();
            context.JSInterop.SetupModule("Radzen.createMenu", _ => true);
            var activities = CreateActivities();
            var component = context.Render<ContinueWorkingComponent>(parameters =>
                parameters.Add(item => item.Activities, activities));

            Assert.Contains("Recent Activity", component.Markup);
            foreach (var activity in activities)
            {
                Assert.Contains(activity.ActivityTitle, component.FindAll("div").Select(item => item.TextContent.Trim()));
                Assert.Contains($"{activity.ActivityIdentifier} / {activity.WorkItem.Project.ShortName}",
                    component.FindAll("div").Select(item => item.TextContent.Trim()));
            }
            Assert.Equal(2, component.FindAll("div").Count(item => item.TextContent.Trim() == "0h 0m"));
            Assert.Contains("Yesterday", component.FindAll("div").Select(item => item.TextContent.Trim()));
            Assert.Single(component.FindComponents<RadzenCard>());
            Assert.NotEmpty(component.FindComponents<RadzenStack>());
            Assert.Equal(2, component.FindAll("button").Count);
            Assert.Collection(component.FindComponents<RadzenMenuItem>().Where(item => item.Instance.Text == "Start Activity"),
                item => AssertResumeMenuItem(item.Instance), item => AssertResumeMenuItem(item.Instance));
        }
    }

    [Fact]
    public void ClickingSelectedResumeControlDeliversThatActivityExactlyOnce()
    {
        using (var context = new BunitContext())
        {
            context.Services.AddScoped<DialogService>();
            ActivityMenuTestServices.Register(context.Services);
            context.Services.AddScoped<ContextMenuService>();
            context.JSInterop.SetupModule("Radzen.createMenu", _ => true);
            var activities = CreateActivities();
            var received = new List<MyDayActivitySummary>();
            var component = context.Render<ContinueWorkingComponent>(parameters => parameters
                .Add(item => item.Activities, activities)
                .Add(item => item.OnResumeWorkClicked, (MyDayActivitySummary summary) => received.Add(summary)));

            component.FindAll("button")[1].Click();
            Assert.Empty(received);
            component.FindAll(".rz-navigation-menu")[1]
                .QuerySelectorAll(".rz-navigation-item-link")
                .Single(item => item.TextContent.Contains("Start Activity")).Click();

            Assert.Same(activities[1], Assert.Single(received));
        }
    }

    [Fact]
    public void ClickingWithoutCallbackIsSafeAndParameterUpdatesReplaceControls()
    {
        using (var context = new BunitContext())
        {
            context.Services.AddScoped<DialogService>();
            ActivityMenuTestServices.Register(context.Services);
            context.Services.AddScoped<ContextMenuService>();
            context.JSInterop.SetupModule("Radzen.createMenu", _ => true);
            var activities = CreateActivities();
            var component = context.Render<ContinueWorkingComponent>(parameters =>
                parameters.Add(item => item.Activities, activities));

            component.FindAll("button")[0].Click();
            component.FindAll(".rz-navigation-menu")[0]
                .QuerySelectorAll(".rz-navigation-item-link")
                .Single(item => item.TextContent.Contains("Start Activity")).Click();
            Assert.Equal(2, component.FindAll("button").Count);

            component.Render(parameters => parameters.Add(item => item.Activities, [activities[1]]));

            Assert.DoesNotContain("First task", component.Markup);
            Assert.DoesNotContain("APP-17", component.Markup);
            Assert.Contains("Second task", component.Markup);
            Assert.Contains("APP-29", component.Markup);
            Assert.Single(component.FindAll("button"));

            component.Render(parameters => parameters.Add(item => item.Activities, []));

            Assert.DoesNotContain("Second task", component.Markup);
            Assert.Empty(component.FindComponents<RadzenButton>());
            Assert.Empty(component.FindAll("button"));
            Assert.Contains("Recent Activity", component.Markup);
        }
    }

    private static void AssertResumeMenuItem(RadzenMenuItem item)
    {
        Assert.Equal("play_arrow", item.Icon);
        Assert.Equal("Start Activity", item.Text);
        Assert.True(item.Click.HasDelegate);
    }

    private static List<MyDayActivitySummary> CreateActivities() =>
    [
        new() { WorkItem = new() { Project = new() { Key = "APP", ShortName = "Application" }, ActivityNumber = "17", Title = "First task" }, LastWorked = DateTime.Today.AddDays(-1) },
        new() { WorkItem = new() { Project = new() { Key = "APP", ShortName = "Application" }, ActivityNumber = "29", Title = "Second task" }, LastWorked = new DateTime(2001, 1, 3) }
    ];
}

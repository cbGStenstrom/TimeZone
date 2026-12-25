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
            context.JSInterop.Mode = JSRuntimeMode.Loose;
            var contextMenu = context.Render<RadzenContextMenu>();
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
            for (var index = 0; index < activities.Count; index++)
            {
                component.OpenPopup(index);
                var link = Assert.Single(contextMenu.PopupLinks(), l => l.TextContent.Contains("Resume Work"));
                Assert.Contains("play_arrow", link.TextContent);
            }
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
            context.JSInterop.Mode = JSRuntimeMode.Loose;
            var contextMenu = context.Render<RadzenContextMenu>();
            var activities = CreateActivities();
            var received = new List<MyDayActivitySummary>();
            var component = context.Render<ContinueWorkingComponent>(parameters => parameters
                .Add(item => item.Activities, activities)
                .Add(item => item.OnResumeWorkClicked, (MyDayActivitySummary summary) => received.Add(summary)));

            component.OpenPopup(1);
            Assert.Empty(received);
            contextMenu.ClickPopupItem("Resume Work");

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
            context.JSInterop.Mode = JSRuntimeMode.Loose;
            var contextMenu = context.Render<RadzenContextMenu>();
            var activities = CreateActivities();
            var component = context.Render<ContinueWorkingComponent>(parameters =>
                parameters.Add(item => item.Activities, activities));

            component.OpenPopup(0);
            contextMenu.ClickPopupItem("Resume Work");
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

    private static List<MyDayActivitySummary> CreateActivities() =>
    [
        new() { WorkItem = new() { Project = new() { Key = "APP", ShortName = "Application" }, ActivityNumber = "17", Title = "First task", Type = new() { CategoryKindId = 1 }, WorkflowStep = new() { Role = TimeKeeper.Domain.Enums.WorkflowStepRole.InProgress } }, LastWorked = DateTime.Today.AddDays(-1) },
        new() { WorkItem = new() { Project = new() { Key = "APP", ShortName = "Application" }, ActivityNumber = "29", Title = "Second task", Type = new() { CategoryKindId = 1 }, WorkflowStep = new() { Role = TimeKeeper.Domain.Enums.WorkflowStepRole.InProgress } }, LastWorked = new DateTime(2001, 1, 3) }
    ];
}

using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Radzen;
using Radzen.Blazor;
using TimeKeeper.App.Api.Services;
using TimeKeeper.App.Pages;
using TimeKeeper.App.Services.Interfaces;
using TimeKeeper.Domain.Models;
using TimeKeeper.Domain.Services.Interfaces;
using Xunit;
using Fixture = TimeKeeper.App.Tests.Components.Dialogs.CurrentActivityDialogTests.WorkflowFixture;

namespace TimeKeeper.App.Tests.Components;

public class WorkItemMgrPageStepColumnTests
{
    [Fact]
    public void GridShowsStatusInPlaceOfReviewAndOpenAndLeavesItEmptyWithoutWorkflow()
    {
        using var context = new BunitContext();
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        var items = new List<WorkItem>
        {
            new() { Id = 1, IsOpen = true, Type = new WorkItemType { Name = "Story" }, Title = "With workflow", IsInReview = true, WorkflowStep = new WorkflowStep { Id = 3, Name = "Code Review" } },
            new() { Id = 2, IsOpen = true, Type = new WorkItemType { Name = "Task" }, Title = "No workflow" }
        };
        context.Services.AddSingleton(new SessionService());
        context.Services.AddScoped<DialogService>();
        context.Services.AddScoped<ContextMenuService>();
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        context.Services.AddScoped<NotificationService>();
        ActivityMenuTestServices.Register(context.Services);
        context.Services.AddSingleton(Fixture.Proxy<IWorkLauncherService>((method, _) => throw new InvalidOperationException(method.Name)));
        context.Services.AddSingleton(Fixture.Proxy<ITimeEntryService>((method, _) => throw new InvalidOperationException(method.Name)));
        context.Services.AddSingleton(Fixture.Proxy<ILaborerService>((method, _) => throw new InvalidOperationException(method.Name)));
        context.Services.AddSingleton(Fixture.Proxy<IProjectService>((method, _) => Task.FromResult(new List<Project>())));
        context.Services.AddSingleton(Fixture.Proxy<IWorkItemService>((method, _) =>
            method.Name == nameof(IWorkItemService.GetFilteredWorkItems)
                ? Task.FromResult(items)
                : throw new InvalidOperationException(method.Name)));

        var page = context.Render<WorkItemMgrPage>();

        var headers = page.FindAll("th").Select(th => th.TextContent.Trim()).ToList();
        Assert.DoesNotContain("Review", headers);
        Assert.DoesNotContain("Open", headers);
        Assert.Equal(headers.IndexOf("Title") + 1, headers.IndexOf("Status"));
        Assert.Equal(headers.IndexOf("Status") + 1, headers.IndexOf("Billable"));

        page.WaitForAssertion(() => Assert.Equal(2, page.FindAll("tbody tr").Count));
        var rows = page.FindAll("tbody tr");
        int step = headers.IndexOf("Status");
        Assert.Equal("Code Review", rows[0].QuerySelectorAll("td")[step].TextContent.Trim());
        Assert.Equal(string.Empty, rows[1].QuerySelectorAll("td")[step].TextContent.Trim());
    }
}

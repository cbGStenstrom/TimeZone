using System.Reflection;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Radzen;
using Radzen.Blazor;
using TimeKeeper.App.Api.Services;
using TimeKeeper.App.Components;
using TimeKeeper.App.Components.Dialogs;
using TimeKeeper.App.Services.Interfaces;
using TimeKeeper.Domain.Enums;
using TimeKeeper.Domain.Models;
using TimeKeeper.Domain.Services.Interfaces;
using Xunit;

namespace TimeKeeper.App.Tests.Components;

public class ActivityActionsMenuSubmitPrTests
{
    private sealed class Harness : IDisposable
    {
        public BunitContext Context { get; } = new();
        public List<string> Calls { get; } = [];
        public TimeEntry? EndedWith { get; private set; }
        public TimeEntry? UpdatedWith { get; private set; }
        public (bool InReview, int? Step)? ReviewState { get; private set; }
        public ActivityMenuTestServices.RecordingLauncher Launcher { get; } = new();
        public int Opened { get; private set; }
        public int Changed { get; private set; }
        public int Started { get; private set; }
        public (int WorkItemId, int StepId)? PendingWhenStarted { get; private set; }
        public IRenderedComponent<RadzenContextMenu> ContextMenu { get; }
        public IRenderedComponent<ActivityActionsMenu> Menu { get; }
        public DialogService Dialogs => this.Context.Services.GetRequiredService<DialogService>();

        public Harness(WorkflowStepRole role, bool running, List<WorkflowStep> steps, bool endSucceeds = true)
        {
            this.Context.Services.AddSingleton(Proxy<IWorkItemService>((method, args) =>
            {
                this.Calls.Add(method.Name);
                if (method.Name == nameof(IWorkItemService.GetWorkflowStepsByRole)) return Task.FromResult(steps);
                if (method.Name == nameof(IWorkItemService.SetWorkItemReviewState))
                {
                    this.ReviewState = ((bool)args[1]!, (int?)args[3]);
                    return Task.FromResult(true);
                }
                throw new InvalidOperationException(method.Name);
            }));
            this.Context.Services.AddSingleton(Proxy<ITimeEntryService>((method, args) =>
            {
                this.Calls.Add(method.Name);
                if (method.Name == nameof(ITimeEntryService.UpdateTimeEntry))
                {
                    this.UpdatedWith = (TimeEntry)args[0]!;
                    return Task.FromResult(this.UpdatedWith);
                }
                if (method.Name != nameof(ITimeEntryService.EndWorkOnWorkItem)) throw new InvalidOperationException(method.Name);
                this.EndedWith = (TimeEntry)args[0]!;
                return Task.FromResult<TimeEntry?>(endSucceeds ? new TimeEntry { EndWork = DateTime.Now } : null);
            }));
            this.Context.Services.AddSingleton<IWorkLauncherService>(this.Launcher);
            this.Context.Services.AddSingleton(new SessionService { User = new Laborer { Username = "tester" } });
            this.Context.Services.AddScoped<DialogService>();
            this.Context.Services.AddScoped<NotificationService>();
            this.Context.Services.AddScoped<ContextMenuService>();
            ActivityMenuTestServices.Register(this.Context.Services);
            this.Context.JSInterop.Mode = JSRuntimeMode.Loose;
            this.Dialogs.OnOpen += (_, _, _, _) => this.Opened++;
            this.ContextMenu = this.Context.Render<RadzenContextMenu>();

            var item = new WorkItem
            {
                Id = 1,
                Type = new WorkItemType { CategoryId = 1, CategoryKindId = 1 },
                WorkflowStep = new WorkflowStep { Id = 3, Role = role }
            };
            this.Menu = this.Context.Render<ActivityActionsMenu>(p => p
                .Add(c => c.WorkItem, item)
                .Add(c => c.ActiveTimeEntry, running ? new TimeEntry { Id = 5, WorkItemId = 1, LaborerId = 2, StartWork = DateTime.Now.AddHours(-1) } : null)
                .Add(c => c.OnChanged, () => this.Changed++)
                .Add(c => c.OnStartActivity, (WorkItem _) =>
                {
                    this.Started++;
                    this.PendingWhenStarted = this.Launcher.Pending;
                }));
        }

        public void Click(string text)
        {
            this.OpenMenu();
            this.MenuLinks().Where(l => l.TextContent.Trim().EndsWith(text)).OrderBy(l => l.TextContent.Length).First().Click();
        }

        public string[] Items()
        {
            this.OpenMenu();
            return this.MenuLinks().Select(l => l.TextContent.Trim()).ToArray();
        }

        private void OpenMenu() => this.Menu.Find(".tz-popup-menu-button").Click();

        private IReadOnlyList<AngleSharp.Dom.IElement> MenuLinks() =>
            this.ContextMenu.WaitForElements(".rz-navigation-item-link");

        public void WaitForDialog(int count) => this.Menu.WaitForState(() => this.Opened >= count);

        public void Dispose() => this.Context.Dispose();
    }

    private static List<WorkflowStep> ReviewSteps() => [new() { Id = 10, Name = "A" }, new() { Id = 11, Name = "B" }];

    [Fact]
    public void SubmitPrAndEndWorkUsesTheFirstReviewStepAndEndsTheEntryInOneCall()
    {
        using var harness = new Harness(WorkflowStepRole.InProgress, running: true, ReviewSteps());

        harness.Click("Submit PR and End Work");
        harness.WaitForDialog(1);
        harness.Dialogs.Close("Opened the PR");
        harness.Menu.WaitForState(() => harness.Changed == 1);

        Assert.Equal(1, harness.Opened);
        Assert.Equal(10, harness.EndedWith!.WorkflowStepId);
        Assert.Equal("Opened the PR", harness.EndedWith.Accomplishment);
        Assert.DoesNotContain(nameof(IWorkItemService.SetWorkItemReviewState), harness.Calls);
    }

    [Fact]
    public void CancellingSubmitPrAndEndWorkChangesNothing()
    {
        using var harness = new Harness(WorkflowStepRole.InProgress, running: true, ReviewSteps());

        harness.Click("Submit PR and End Work");
        harness.WaitForDialog(1);
        harness.Dialogs.Close(null);

        Assert.DoesNotContain(nameof(ITimeEntryService.EndWorkOnWorkItem), harness.Calls);
        Assert.DoesNotContain(nameof(ITimeEntryService.UpdateTimeEntry), harness.Calls);
        Assert.DoesNotContain(nameof(IWorkItemService.SetWorkItemReviewState), harness.Calls);
        Assert.Equal(0, harness.Changed);
    }

    [Fact]
    public void AFailedEndDoesNotAttemptAnySeparateReviewUpdateOrRefresh()
    {
        using var harness = new Harness(WorkflowStepRole.InProgress, running: true, ReviewSteps(), endSucceeds: false);

        harness.Click("Submit PR and End Work");
        harness.WaitForDialog(1);
        harness.Dialogs.Close("Opened the PR");
        harness.Menu.WaitForState(() => harness.Calls.Contains(nameof(ITimeEntryService.EndWorkOnWorkItem)));

        Assert.DoesNotContain(nameof(IWorkItemService.SetWorkItemReviewState), harness.Calls);
        Assert.Equal(0, harness.Changed);
    }

    [Fact]
    public void SubmitPrOnAnIdleActivityMovesToTheFirstReviewStepWithoutPrompting()
    {
        using var harness = new Harness(WorkflowStepRole.InProgress, running: false, ReviewSteps());

        harness.Click("Submit PR");
        harness.Menu.WaitForState(() => harness.Changed == 1);

        Assert.Equal(0, harness.Opened);
        Assert.Equal((true, 10), harness.ReviewState);
    }

    [Fact]
    public void SubmitPrWithoutAReviewStepShowsAnErrorAndChangesNothing()
    {
        using var harness = new Harness(WorkflowStepRole.InProgress, running: true, []);

        harness.Click("Submit PR and End Work");
        harness.Menu.WaitForState(() => harness.Calls.Contains(nameof(IWorkItemService.GetWorkflowStepsByRole)));

        Assert.Equal(0, harness.Opened);
        Assert.Equal([nameof(IWorkItemService.GetWorkflowStepsByRole)], harness.Calls);
        Assert.Equal(0, harness.Changed);
    }

    [Fact]
    public void ReactivateAsksWhichStepWhenSeveralAreInProgressAndCancelChangesNothing()
    {
        using var harness = new Harness(WorkflowStepRole.InReview, running: false, ReviewSteps());

        harness.Click("Reactivate");
        harness.WaitForDialog(1);
        harness.Dialogs.Close(null);

        Assert.Equal([nameof(IWorkItemService.GetWorkflowStepsByRole)], harness.Calls);
        Assert.Equal(0, harness.Changed);

        harness.Click("Reactivate");
        harness.WaitForDialog(2);
        harness.Dialogs.Close(11);
        harness.Menu.WaitForState(() => harness.Changed == 1);

        Assert.Equal((false, 11), harness.ReviewState);
    }

    [Fact]
    public void ReactivateAndBeginWorkPresetsTheStepForTheStartFlowAndChangesNothingItself()
    {
        using var harness = new Harness(WorkflowStepRole.InReview, running: false, [new() { Id = 20, Name = "Doing" }]);

        harness.Click("Reactivate and Begin Work");
        harness.Menu.WaitForState(() => harness.Started == 1);

        Assert.Equal((1, 20), harness.PendingWhenStarted);
        Assert.Null(harness.Launcher.Pending);
        Assert.DoesNotContain(nameof(IWorkItemService.SetWorkItemReviewState), harness.Calls);
    }

    [Fact]
    public void ReactivateWithoutAnInProgressStepChangesNothing()
    {
        using var harness = new Harness(WorkflowStepRole.InReview, running: false, []);

        harness.Click("Reactivate and Begin Work");
        harness.Menu.WaitForState(() => harness.Calls.Contains(nameof(IWorkItemService.GetWorkflowStepsByRole)));

        Assert.Equal(0, harness.Started);
        Assert.Null(harness.ReviewState);
    }

    [Theory]
    [InlineData(WorkflowStepRole.Queued, "Begin Work")]
    [InlineData(WorkflowStepRole.InProgress, "Resume Work")]
    public void BeginAndResumeWorkDelegateToTheHostStartFlow(WorkflowStepRole role, string text)
    {
        using var harness = new Harness(role, running: false, ReviewSteps());

        harness.Click(text);
        harness.Menu.WaitForState(() => harness.Started == 1);

        Assert.Null(harness.PendingWhenStarted);
        Assert.Empty(harness.Calls);
    }

    private static T Proxy<T>(Func<MethodInfo, object?[], object?> invoke) where T : class
    {
        var proxy = DispatchProxy.Create<T, ServiceProxy>();
        ((ServiceProxy)(object)proxy).Handler = invoke;
        return proxy;
    }

    public class ServiceProxy : DispatchProxy
    {
        public Func<MethodInfo, object?[], object?> Handler { get; set; } = default!;

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) =>
            this.Handler(targetMethod ?? throw new InvalidOperationException(), args ?? []);
    }
}

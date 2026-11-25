using System.Linq.Expressions;
using System.Reflection;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Radzen;
using Radzen.Blazor;
using TimeKeeper.App.Api.Services;
using TimeKeeper.App.Components;
using TimeKeeper.App.Components.Dialogs;
using TimeKeeper.App.Components.MyDay;
using TimeKeeper.App.Pages;
using TimeKeeper.App.Services.Interfaces;
using TimeKeeper.App.Shared.Layout;
using TimeKeeper.Domain.Models;
using TimeKeeper.Domain.Services.Interfaces;
using Xunit;

namespace TimeKeeper.App.Tests.Components.Dialogs;

public class CurrentActivityDialogTests
{
    private const string Html = "<p><strong>Done</strong></p><ul><li><a href=\"https://example.invalid\">Details</a></li></ul>";

    [Fact]
    public void DirectDialogComposition()
    {
        using var fixture = new WorkflowFixture();
        var dialog = fixture.Context.Render<CurrentActivityDialog>(p => p.Add(c => c.Entry, fixture.Original));
        Assert.Contains("Stop", dialog.Markup);
    }

    [Fact]
    public void DefaultEditorRetainsHtmlAndSaveDiscardControls()
    {
        using var fixture = new WorkflowFixture();
        fixture.Context.JSInterop.SetupVoid("Radzen.destroyPopup", "popupbtnSave1").SetVoidResult();
        var editor = fixture.Context.Render<TimeEntryEditorComponent>(parameters => parameters
            .Add(component => component.LoadedTimeEntry, new TimeEntry { Accomplishment = Html })
            .Add(component => component.ShowDialogButtons, true));
        Assert.False(editor.Instance.SelectionOnly);
        Assert.Single(editor.FindComponents<RadzenHtmlEditor>());
        Assert.Equal(Html, editor.FindComponent<RadzenHtmlEditor>().Instance.Value);
        Assert.Contains("Discard Time Entry", editor.Markup);
        Assert.Contains("Save", editor.Markup);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CancelDiscardsEditedHtmlWithoutWriting(bool switching)
    {
        using var fixture = new WorkflowFixture();
        await fixture.Open(switching);
        await fixture.Edit(Html);
        fixture.Button("Cancel").Click();
        fixture.Host.WaitForAssertion(() => Assert.Empty(fixture.Host.FindComponents<CurrentActivityDialog>()));
        Assert.Equal("Original", fixture.Original.Accomplishment);
        Assert.Null(fixture.Original.EndWork);
        Assert.False(fixture.Original.WorkItem!.IsInReview);
        Assert.Equal(0, fixture.Completions);
        Assert.Equal(0, fixture.Starts);
    }

    [Theory]
    [InlineData(false, false, "")]
    [InlineData(false, true, Html)]
    [InlineData(true, false, Html)]
    [InlineData(true, false, "")]
    [InlineData(true, true, Html)]
    public async Task CompletionPreservesHtmlAndTransitionsOnlyAfterSave(bool switching, bool review, string html)
    {
        using var fixture = new WorkflowFixture();
        await fixture.Open(switching);
        await fixture.Edit(html);
        fixture.Button(review ? "Submit As PR" : switching ? "Next" : "Stop").Click();
        Assert.Equal(1, fixture.Completions);
        Assert.Equal(html, fixture.CompletedDraft!.Accomplishment);
        Assert.Equal(fixture.Original.Id, fixture.CompletedDraft.Id);
        Assert.True(fixture.PreserveStatus);
        Assert.Equal(review, fixture.Review);
        Assert.Equal(1, fixture.Refreshes);
        Assert.Equal(0, fixture.Starts);
        Assert.Null(fixture.Original.EndWork);
        if (switching)
        {
            Assert.Single(fixture.Host.FindComponents<CurrentActivityDialog>());
            Assert.Empty(fixture.Host.FindComponents<RadzenHtmlEditor>());
            Assert.Empty(fixture.Host.FindComponents<RadzenDatePicker<DateTime?>>());
            Assert.True(fixture.Button("Start Work").HasAttribute("disabled"));
            fixture.Button("Cancel").Click();
            Assert.NotNull(fixture.Completed!.EndWork);
            Assert.Equal(review, fixture.Completed.WorkItem!.IsInReview);
        }
        fixture.Host.WaitForAssertion(() => Assert.Empty(fixture.Host.FindComponents<CurrentActivityDialog>()));
    }

    [Theory]
    [InlineData("throw", false)]
    [InlineData("null", false)]
    [InlineData("throw", true)]
    [InlineData("null", true)]
    public async Task FailedCompletionRetainsInputAndAllowsRetry(string failure, bool review)
    {
        using var fixture = new WorkflowFixture { CompletionFailure = failure };
        await fixture.Open(true);
        await fixture.Edit(Html);
        fixture.Button(review ? "Submit As PR" : "Next").Click();
        Assert.Single(fixture.Host.FindComponents<RadzenHtmlEditor>());
        Assert.Equal(Html, fixture.Host.FindComponent<RadzenHtmlEditor>().Instance.Value);
        Assert.Equal(0, fixture.Refreshes);
        Assert.False(fixture.Button("Next").HasAttribute("disabled"));
        fixture.CompletionFailure = null;
        fixture.Button(review ? "Submit As PR" : "Next").Click();
        Assert.NotNull(fixture.Button("Start Work"));
    }

    [Fact]
    public async Task RefreshFailureRetriesRefreshWithoutRepeatingCompletionOrStart()
    {
        using var fixture = new WorkflowFixture { FailRefresh = true };
        await fixture.Open(true);
        fixture.Button("Next").Click();
        Assert.Single(fixture.Host.FindComponents<RadzenHtmlEditor>());
        fixture.FailRefresh = false;
        fixture.Button("Next").Click();
        Assert.Equal(1, fixture.Completions);
        await fixture.Select(new WorkItem { Id = 8 });
        fixture.FailRefresh = true;
        fixture.Button("Start Work").Click();
        Assert.Single(fixture.Host.FindComponents<CurrentActivityDialog>());
        fixture.FailRefresh = false;
        fixture.Button("Start Work").Click();
        Assert.Equal(1, fixture.Starts);
        fixture.Host.WaitForAssertion(() => Assert.Empty(fixture.Host.FindComponents<CurrentActivityDialog>()));
    }

    [Theory]
    [InlineData("throw")]
    [InlineData("null")]
    [InlineData("invalid")]
    public async Task SelectionRequiresPersistedIdentityAndFailedStartKeepsStepTwo(string failure)
    {
        using var fixture = new WorkflowFixture { StartFailure = failure };
        await fixture.Open(true);
        fixture.Button("Next").Click();
        await fixture.Select(new WorkItem());
        Assert.True(fixture.Button("Start Work").HasAttribute("disabled"));
        await fixture.Select(new WorkItem { Id = 8 });
        Assert.False(fixture.Button("Start Work").HasAttribute("disabled"));
        await fixture.Host.InvokeAsync(() => fixture.Host.FindComponent<TimeEntryEditorComponent>()
            .Instance.LoadedTimeEntryChanged.InvokeAsync(new TimeEntry { WorkItemId = 9, WorkItem = new() { Id = 8 } }));
        Assert.True(fixture.Button("Start Work").HasAttribute("disabled"));
        await fixture.Select(new WorkItem { Id = 8 });
        Assert.Equal(0, fixture.Starts);
        fixture.Button("Start Work").Click();
        Assert.Single(fixture.Host.FindComponents<CurrentActivityDialog>());
        Assert.Equal(1, fixture.Refreshes);
        fixture.StartFailure = null;
        fixture.Button("Start Work").Click();
        fixture.Host.WaitForAssertion(() => Assert.Empty(fixture.Host.FindComponents<CurrentActivityDialog>()));
        Assert.Equal(8, fixture.StartedDraft!.WorkItemId);
        Assert.Equal(fixture.User.Id, fixture.StartedDraft.LaborerId);
        Assert.Null(fixture.StartedDraft.EndWork);
        Assert.Same(fixture.User, fixture.StartUser);
    }

    [Fact]
    public async Task InFlightCompletionDisablesIndependentButtonsAndDoesNotDuplicateWrites()
    {
        using var fixture = new WorkflowFixture();
        fixture.PendingCompletion = new(TaskCreationOptions.RunContinuationsAsynchronously);
        await fixture.Open(true);
        var click = fixture.Button("Next").ClickAsync(new());
        fixture.Host.WaitForAssertion(() => Assert.All(new[] { "Cancel", "Next", "Submit As PR" },
            text => Assert.True(fixture.Button(text).HasAttribute("disabled"))));
        Assert.Equal(1, fixture.Completions);
        fixture.PendingCompletion.SetResult(fixture.CompletedResult(false));
        await click;
        Assert.Equal(1, fixture.Completions);
        Assert.True(fixture.Button("Start Work").HasAttribute("disabled"));
    }

    [Fact]
    public async Task ExistingPickerOpensInsideSwitchAndSelectionOnlyEditorReportsItsSelection()
    {
        using var fixture = new WorkflowFixture();
        fixture.PickerItems.Add(new WorkItem { Id = 8, Title = "Selected work", Project = new() });
        await fixture.Open(true);
        fixture.Button("Next").Click();
        fixture.Context.JSInterop.SetupVoid("Radzen.preventArrows", _ => true).SetVoidResult();
        fixture.Context.JSInterop.SetupModule("Radzen.createDropDown", _ => true);
        fixture.Context.JSInterop.SetupVoid("Radzen.preventDefaultKeys", _ => true).SetVoidResult();
        fixture.Button("Select A Workitem").Click();
        var picker = fixture.Host.FindComponent<WorkItemListComponent>();
        Assert.True(picker.Instance.OpenInDialog);
        Assert.Single(fixture.Host.FindComponents<CurrentActivityDialog>());
        var dropdown = picker.FindComponent<RadzenDropDown<int>>();
        await picker.InvokeAsync(() => dropdown.Instance.ValueChanged.InvokeAsync(8));
        await picker.InvokeAsync(() => dropdown.Instance.Change.InvokeAsync(8));
        fixture.Button("OK").Click();
        fixture.Host.WaitForAssertion(() => Assert.Empty(fixture.Host.FindComponents<WorkItemListComponent>()));
        Assert.False(fixture.Button("Start Work").HasAttribute("disabled"));
        Assert.Equal(0, fixture.Starts);
        fixture.Button("Start Work").Click();
        Assert.Equal(8, fixture.StartedDraft!.WorkItemId);
    }

    [Fact]
    public async Task InFlightStartLocksSelectionAndActionsUntilPersistenceSucceeds()
    {
        using var fixture = new WorkflowFixture();
        await fixture.Open(true);
        fixture.Button("Next").Click();
        await fixture.Select(new WorkItem { Id = 8 });
        fixture.PendingStart = new(TaskCreationOptions.RunContinuationsAsynchronously);
        var click = fixture.Button("Start Work").ClickAsync(new());
        fixture.Host.WaitForAssertion(() =>
        {
            Assert.True(fixture.Button("Start Work").HasAttribute("disabled"));
            Assert.True(fixture.Button("Cancel").HasAttribute("disabled"));
            Assert.True(fixture.Host.FindComponent<TimeEntryEditorComponent>().Instance.SelectionDisabled);
        });
        Assert.Equal(1, fixture.Starts);
        fixture.PendingStart.SetResult(new TimeEntry { Id = 99, WorkItemId = 8, LaborerId = 7, StartWork = DateTime.UtcNow });
        await click;
        Assert.Equal(1, fixture.Starts);
        fixture.Host.WaitForAssertion(() => Assert.Empty(fixture.Host.FindComponents<CurrentActivityDialog>()));
    }

    internal sealed class WorkflowFixture : IDisposable
    {
        internal BunitContext Context { get; } = new();
        internal IRenderedComponent<RadzenDialog> Host { get; }
        internal TimeEntry Original { get; } = new()
        {
            Id = 12, WorkItemId = 4, LaborerId = 7, StartWork = DateTime.Now.AddHours(-1),
            Accomplishment = "Original", WorkItem = new() { Id = 4, Title = "Original work", Project = new() }
        };
        internal Laborer User { get; } = new() { Id = 7, Username = "fixture" };
        internal TimeEntry? Active { get; set; }
        internal TimeEntry? ActiveAfterCompletion { get; set; }
        internal int ActiveReads { get; private set; }
        internal TimeEntry? Completed { get; private set; }
        internal TimeEntry? CompletedDraft { get; private set; }
        internal TimeEntry? StartedDraft { get; private set; }
        internal Laborer? StartUser { get; private set; }
        internal bool FailRefresh { get; set; }
        internal int Refreshes { get; private set; }
        internal int Completions { get; private set; }
        internal int Starts { get; private set; }
        internal bool PreserveStatus { get; private set; }
        internal bool Review { get; private set; }
        internal string? CompletionFailure { get; set; }
        internal string? StartFailure { get; set; }
        internal TaskCompletionSource<TimeEntry?>? PendingCompletion { get; set; }
        internal TaskCompletionSource<TimeEntry>? PendingStart { get; set; }
        internal List<WorkItem> PickerItems { get; } = [];
        internal DialogService Dialogs => this.Context.Services.GetRequiredService<DialogService>();

        internal WorkflowFixture()
        {
            this.Active = this.Original;
            this.Context.Services.AddSingleton(new SessionService { User = this.User });
            this.Context.Services.AddScoped<DialogService>();
            this.Context.Services.AddScoped<ContextMenuService>();
            this.Context.Services.AddSingleton(Proxy<IWorkLauncherService>((method, _) =>
                throw new InvalidOperationException("Unexpected launcher call: " + method.Name)));
            this.Context.Services.AddScoped<NotificationService>();
            this.Context.Services.AddSingleton(Proxy<ITimeEntryService>(this.TimeCall));
            this.Context.Services.AddSingleton(Proxy<IWorkItemService>((method, _) => method.Name == nameof(IWorkItemService.GetFilteredWorkItems)
                ? Task.FromResult(this.PickerItems) : throw new InvalidOperationException(method.Name)));
            this.Context.Services.AddSingleton(Proxy<IProjectService>((method, _) => method.Name == nameof(IProjectService.GetProjects)
                ? Task.FromResult(new List<Project>()) : throw new InvalidOperationException(method.Name)));
            this.Context.Services.AddSingleton(Proxy<ILaborerService>((method, _) => throw new InvalidOperationException(method.Name)));
            this.Context.JSInterop.Setup<string>("Radzen.openDialog", _ => true).SetResult(string.Empty);
            this.Context.JSInterop.Setup<string>("Radzen.closeDialog", _ => true).SetResult(string.Empty);
            this.Context.JSInterop.SetupModule("Radzen.createEditor", _ => true);
            this.Context.JSInterop.SetupModule("Radzen.createNumeric", _ => true);
            this.Context.JSInterop.SetupVoid("Radzen.destroyEditor", _ => true).SetVoidResult();
            this.Context.JSInterop.SetupVoid("Radzen.innerHTML", _ => true).SetVoidResult();
            this.Host = this.Context.Render<RadzenDialog>();
        }

        internal AngleSharp.Dom.IElement Button(string text) => this.Host.FindComponents<RadzenButton>()
            .Single(button => button.Instance.Text == text).Find("button");

        internal async Task Open(bool switching)
        {
            await this.Host.InvokeAsync(() =>
            {
                _ = this.Dialogs.OpenAsync<CurrentActivityDialog>("Current", new()
                {
                    [nameof(CurrentActivityDialog.Entry)] = this.Original,
                    [nameof(CurrentActivityDialog.SwitchActivity)] = switching,
                    [nameof(CurrentActivityDialog.OnSaved)] = EventCallback.Factory.Create<TimeEntry>(this, (TimeEntry _) =>
                    {
                        this.Refreshes++;
                        if (this.FailRefresh) throw new InvalidOperationException("Refresh failed");
                    })
                });
            });
        }

        internal Task Edit(string html) => this.Host.InvokeAsync(() =>
            this.Host.FindComponent<RadzenHtmlEditor>().Instance.ValueChanged.InvokeAsync(html));

        // Exercise the editor's public selection notification, not private workflow handlers.
        internal Task Select(WorkItem item) => this.Host.InvokeAsync(() =>
            this.Host.FindComponent<TimeEntryEditorComponent>().Instance.LoadedTimeEntryChanged.InvokeAsync(
                new TimeEntry { WorkItem = item, WorkItemId = item.Id }));

        internal TimeEntry CompletedResult(bool review) => new()
        {
            Id = this.Original.Id, WorkItemId = this.Original.WorkItemId, LaborerId = this.User.Id,
            StartWork = this.Original.StartWork, EndWork = DateTime.UtcNow,
            Accomplishment = this.CompletedDraft?.Accomplishment,
            WorkItem = new() { Id = this.Original.WorkItemId, IsInReview = review }
        };

        private object? TimeCall(MethodInfo method, object?[] args)
        {
            switch (method.Name)
            {
                case nameof(ITimeEntryService.GetActiveTimeEntry):
                    this.ActiveReads++;
                    if (this.FailRefresh) throw new InvalidOperationException("Refresh failed");
                    return Task.FromResult(this.Active);
                case nameof(ITimeEntryService.GetFilteredTimeEntries):
                    return Task.FromResult<IEnumerable<TimeEntry>>([]);
                case nameof(ITimeEntryService.EndWorkOnWorkItem):
                    this.Completions++;
                    this.CompletedDraft = Assert.IsType<TimeEntry>(args[0]);
                    Assert.Equal(this.User.Username, args[1]);
                    this.Review = (bool)args[2]!;
                    Assert.False((bool)args[3]!);
                    this.PreserveStatus = (bool)args[4]!;
                    if (this.PendingCompletion != null) return this.PendingCompletion.Task;
                    if (this.CompletionFailure == "throw") throw new InvalidOperationException("Save failed");
                    if (this.CompletionFailure == "null") return Task.FromResult<TimeEntry?>(null);
                    this.Completed = this.CompletedResult(this.Review);
                    this.Active = this.ActiveAfterCompletion;
                    return Task.FromResult<TimeEntry?>(this.Completed);
                case nameof(ITimeEntryService.StartWorkOnWorkItem):
                    this.Starts++;
                    this.StartedDraft = Assert.IsType<TimeEntry>(args[0]);
                    this.StartUser = Assert.IsType<Laborer>(args[1]);
                    if (this.PendingStart != null) return this.PendingStart.Task;
                    if (this.StartFailure == "throw") throw new InvalidOperationException("Start failed");
                    if (this.StartFailure == "null") return Task.FromResult<TimeEntry>(null!);
                    if (this.StartFailure == "invalid") return Task.FromResult(new TimeEntry());
                    this.Active = new TimeEntry { Id = 13, WorkItemId = this.StartedDraft.WorkItemId,
                        LaborerId = this.User.Id, StartWork = DateTime.UtcNow,
                        WorkItem = new() { Id = this.StartedDraft.WorkItemId, Title = "Replacement work", Project = new() } };
                    return Task.FromResult(this.Active);
                default: throw new InvalidOperationException("Unexpected service call: " + method.Name);
            }
        }

        internal static T Proxy<T>(Func<MethodInfo, object?[], object?> handler) where T : class
        {
            var proxy = DispatchProxy.Create<T, ServiceProxy>();
            ((ServiceProxy)(object)proxy).Handler = handler;
            return proxy;
        }

        public void Dispose() => this.Context.Dispose();
    }

    public class ServiceProxy : DispatchProxy
    {
        public Func<MethodInfo, object?[], object?> Handler { get; set; } = default!;
        protected override object? Invoke(MethodInfo? method, object?[]? args) =>
            this.Handler(method ?? throw new InvalidOperationException(), args ?? []);
    }
}

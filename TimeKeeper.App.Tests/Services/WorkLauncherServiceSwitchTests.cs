using System.Linq.Expressions;
using System.Reflection;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Radzen;
using TimeKeeper.App.Api.Services;
using TimeKeeper.App.Components.Dialogs;
using TimeKeeper.App.Services;
using TimeKeeper.Domain.Models;
using TimeKeeper.Domain.Services.Interfaces;
using Xunit;
using Entity = TimeKeeper.DataAccess.Entities.TimeEntry;

namespace TimeKeeper.App.Tests.Services;

/// <summary>
///  Exercises the real <see cref="WorkLauncherService"/> with the real dialog service and Start Work
///  dialog, against an in-memory time entry store.
/// </summary>
public class WorkLauncherServiceSwitchTests
{
    private sealed class Store : IDisposable
    {
        public BunitContext Context { get; } = new();
        public List<(int Id, DateTime? EndWork)> Updates { get; } = [];
        public List<Entity> Stored { get; } = [new() { Id = 5, WorkItemId = 1 }];
        public TimeEntry Active { get; } = new() { Id = 5, WorkItemId = 1, LaborerId = 2, StartWork = DateTime.Now.AddHours(-1) };
        public WorkLauncherService Launcher { get; }
        public DialogService Dialogs { get; }
        public IRenderedComponent<TimeEntryEditorDialog> Editor { get; }
        public TimeEntry? StartDialogEntry { get; private set; }
        public TimeEntry? ReplacedEntry { get; private set; }

        public Store()
        {
            var service = DispatchProxy.Create<ITimeEntryService, Proxy>();
            ((Proxy)(object)service).Handler = this.Handle;
            this.Context.Services.AddSingleton(service);
            this.Context.Services.AddSingleton(DispatchProxy.Create<ILaborerService, Proxy>());
            this.Context.Services.AddSingleton(DispatchProxy.Create<IProjectService, Proxy>());
            this.Context.Services.AddSingleton(DispatchProxy.Create<IWorkItemService, Proxy>());
            this.Context.Services.AddScoped<DialogService>();
            this.Context.Services.AddScoped<NotificationService>();
            this.Context.Services.AddSingleton(new SessionService());
            this.Dialogs = this.Context.Services.GetRequiredService<DialogService>();
            this.Editor = this.Context.Render<TimeEntryEditorDialog>();
            this.Launcher = new WorkLauncherService(service);
        }

        private object? Handle(MethodInfo method, object?[] args)
        {
            switch (method.Name)
            {
                case nameof(ITimeEntryService.GetActiveTimeEntry):
                    return Task.FromResult<TimeEntry?>(this.Active.EndWork == null ? this.Active : null);
                case nameof(ITimeEntryService.UpdateTimeEntry):
                    var entry = (TimeEntry)args[0]!;
                    this.Updates.Add((entry.Id, entry.EndWork));
                    return Task.FromResult(entry);
                case nameof(ITimeEntryService.GetFilteredTimeEntries):
                    var filters = (List<Expression<Func<Entity, bool>>>)args[0]!;
                    var rows = this.Stored.Where(e => filters.All(f => f.Compile()(e)))
                        .Select(e => new TimeEntry { Id = e.Id, WorkItemId = e.WorkItemId }).ToList();
                    return Task.FromResult<IEnumerable<TimeEntry>>(rows);
                default:
                    throw new InvalidOperationException(method.Name);
            }
        }

        /// <summary>
        ///  Starts work on activity 2 while activity 1 runs, confirms the switch and lets the test
        ///  decide how the Start Work dialog ends.
        /// </summary>
        public async Task Switch(Action<DialogService> endStartDialog)
        {
            int opened = 0;
            this.Dialogs.OnOpen += (_, _, parameters, _) =>
            {
                opened++;
                if (opened == 1) this.Dialogs.Close(true);
                else
                {
                    this.StartDialogEntry = (TimeEntry)parameters["LoadedTimeEntry"];
                    this.ReplacedEntry = parameters.TryGetValue("ReplacesTimeEntry", out var r) ? (TimeEntry)r : null;
                    endStartDialog(this.Dialogs);
                }
            };

            await this.Launcher.StartWork(new WorkItem { Id = 2 }, this.Editor.Instance, new Laborer { Id = 2 },
                this.Dialogs, default);
        }

        public void Dispose() => this.Context.Dispose();
    }

    public class Proxy : DispatchProxy
    {
        public Func<MethodInfo, object?[], object?> Handler { get; set; } = default!;

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) =>
            this.Handler(targetMethod!, args ?? []);
    }

    [Fact]
    public async Task CancellingTheStartWorkDialogNeverTouchesTheRunningEntry()
    {
        using var store = new Store();

        await store.Switch(dialogs => dialogs.Close(null));

        Assert.Empty(store.Updates);
        Assert.Null(store.Active.EndWork);
        Assert.Equal(5, store.ReplacedEntry!.Id);
    }

    [Fact]
    public async Task DecliningTheSwitchPromptOpensNothing()
    {
        using var store = new Store();
        int opened = 0;
        store.Dialogs.OnOpen += (_, _, _, _) => { opened++; store.Dialogs.Close(false); };

        await store.Launcher.StartWork(new WorkItem { Id = 2 }, store.Editor.Instance, new Laborer { Id = 2 },
            store.Dialogs, default);

        Assert.Equal(1, opened);
        Assert.Empty(store.Updates);
    }

    [Fact]
    public async Task ThePresetStepIsCarriedOnTheStartWorkEntry()
    {
        using var store = new Store();
        store.Launcher.SetPendingStep(2, 20);

        await store.Switch(dialogs => dialogs.Close(null));

        Assert.Equal(20, store.StartDialogEntry!.WorkflowStepId);
    }
}

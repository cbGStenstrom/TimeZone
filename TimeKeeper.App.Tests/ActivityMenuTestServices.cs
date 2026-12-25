using System.Reflection;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Radzen;
using TimeKeeper.App.Api.Services;
using TimeKeeper.App.Components.Dialogs;
using TimeKeeper.App.Services.Interfaces;
using TimeKeeper.Domain.Models;
using TimeKeeper.Domain.Services;
using TimeKeeper.Domain.Services.Interfaces;

namespace TimeKeeper.App.Tests;

/// <summary>
///  Registers the services every host of the activity actions menu needs, with data services that
///  fail loudly if a test unexpectedly performs an action.
/// </summary>
internal static class ActivityMenuTestServices
{
    /// <summary>
    ///  Adds the menu's dependencies to the container, keeping any registration already present.
    /// </summary>
    /// <param name="services">
    ///  The container of the test.</param>
    public static void Register(IServiceCollection services)
    {
        services.TryAddSingleton<IActivityCapabilityPolicy, ActivityCapabilityPolicy>();
        services.AddSingleton<IActivityMenuService, ActivityMenuService>();
        services.TryAddScoped<DialogService>();
        services.TryAddScoped<NotificationService>();
        services.TryAddSingleton(new SessionService());
        services.TryAddSingleton(Throwing<ITimeEntryService>());
        services.TryAddSingleton(Throwing<IWorkItemService>());
        services.TryAddSingleton<IWorkLauncherService>(new RecordingLauncher());
    }

    /// <summary>
    ///  A launcher that records the preset step instead of opening dialogs.
    /// </summary>
    public sealed class RecordingLauncher : IWorkLauncherService
    {
        public (int WorkItemId, int StepId)? Pending { get; private set; }
        public (int WorkItemId, int StepId)? PendingAtStart { get; private set; }
        public int Starts { get; private set; }

        public Task StartWork(WorkItem workItem, TimeEntryEditorDialog dialog, Laborer user, DialogService dialogService, EventCallback<TimeEntry> callback) => Task.CompletedTask;

        public void SetPendingStep(int workItemId, int stepId) => this.Pending = (workItemId, stepId);

        public void ClearPendingStep() => this.Pending = null;

        public void MarkStart() { this.Starts++; this.PendingAtStart = this.Pending; }
    }

    private static T Throwing<T>() where T : class => DispatchProxy.Create<T, ThrowingProxy>();

    public class ThrowingProxy : DispatchProxy
    {
        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) =>
            throw new InvalidOperationException(targetMethod?.Name);
    }
}

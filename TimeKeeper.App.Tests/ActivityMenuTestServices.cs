using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Radzen;
using TimeKeeper.App.Api.Services;
using TimeKeeper.App.Services;
using TimeKeeper.App.Services.Interfaces;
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
        services.AddSingleton<IActivityMenuItemProvider, ActivityMenuItemProvider>();
        services.TryAddScoped<DialogService>();
        services.TryAddScoped<NotificationService>();
        services.TryAddSingleton(new SessionService());
        services.TryAddSingleton(Throwing<ITimeEntryService>());
        services.TryAddSingleton(Throwing<IWorkItemService>());
    }

    private static T Throwing<T>() where T : class => DispatchProxy.Create<T, ThrowingProxy>();

    public class ThrowingProxy : DispatchProxy
    {
        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) =>
            throw new InvalidOperationException(targetMethod?.Name);
    }
}

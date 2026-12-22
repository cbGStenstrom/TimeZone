using TimeKeeper.App.Models;
using TimeKeeper.Domain.Models;

namespace TimeKeeper.App.Services.Interfaces;

/// <summary>
///  Decides which activity actions apply to an activity and builds the popup menu items for them.
/// </summary>
public interface IActivityMenuItemProvider
{
    /// <summary>
    ///  Builds the ordered menu items that apply to an activity.
    /// </summary>
    /// <param name="workItem">
    ///  The activity the menu is for.</param>
    /// <param name="runningWorkItemId">
    ///  The activity that currently has work running, or <see langword="null"/> when none.</param>
    /// <returns>
    ///  The applicable items in display order.</returns>
    IReadOnlyList<PopupMenuItem> GetItems(WorkItem workItem, int? runningWorkItemId);
}

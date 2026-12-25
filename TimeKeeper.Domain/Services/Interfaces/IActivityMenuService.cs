using TimeKeeper.Domain.Models;
namespace TimeKeeper.Domain.Services.Interfaces;

/// <summary>
///  Owns the activity menu item definitions and evaluates their visibility rules.
/// </summary>
public interface IActivityMenuService
{
    /// <summary>
    ///  Gets the items whose rules are satisfied for the activity.
    /// </summary>
    /// <param name="context">
    ///  The activity state.</param>
    /// <returns>
    ///  The visible items, in menu order.</returns>
    IReadOnlyList<ActivityMenuItemDefinition> GetVisibleItems(ActivityContext context);

    /// <summary>
    ///  Re-checks the rule of an item before its action runs.
    /// </summary>
    /// <param name="key">
    ///  The action key.</param>
    /// <param name="context">
    ///  The activity state.</param>
    /// <returns>
    ///  <see langword="true"/> only when the item exists and its rule is satisfied.</returns>
    bool IsAllowed(string key, ActivityContext context);
}

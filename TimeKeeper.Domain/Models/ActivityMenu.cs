using TimeKeeper.Domain.Enums;
using TimeKeeper.Domain.Services.Interfaces;

namespace TimeKeeper.Domain.Models;

/// <summary>
///  The keys of the activity menu items.
/// </summary>
public static class ActivityMenuKeys
{
    #region constants

    /// <summary>
    ///  Key of the Attend item.
    /// </summary>
    public const string Attend = "Attend";

    /// <summary>
    ///  Key of the Begin Work item.
    /// </summary>
    public const string BeginWork = "BeginWork";

    /// <summary>
    ///  Key of the Reactivate item.
    /// </summary>
    public const string Reactivate = "Reactivate";

    /// <summary>
    ///  Key of the Reactivate and Begin Work item.
    /// </summary>
    public const string ReactivateAndBeginWork = "ReactivateAndBeginWork";

    /// <summary>
    ///  Key of the Resume Work item.
    /// </summary>
    public const string ResumeWork = "ResumeWork";

    /// <summary>
    ///  Key of the End Work item.
    /// </summary>
    public const string EndWork = "EndWork";

    /// <summary>
    ///  Key of the Leave item.
    /// </summary>
    public const string Leave = "Leave";

    /// <summary>
    ///  Key of the Submit PR item.
    /// </summary>
    public const string SubmitPr = "SubmitPr";

    /// <summary>
    ///  Key of the Submit PR and End Work item.
    /// </summary>
    public const string SubmitPrAndEndWork = "SubmitPrAndEndWork";

    /// <summary>
    ///  Key of the Take Now item.
    /// </summary>
    public const string TakeNow = "TakeNow";

    /// <summary>
    ///  Key of the View Notes item.
    /// </summary>
    public const string ViewNotes = "ViewNotes";

    #endregion constants
}

/// <summary>
///  The state of an activity that menu visibility rules are evaluated against.
/// </summary>
/// <param name="WorkItem">
///  The activity.</param>
/// <param name="IsRunning">
///  Whether work is currently running on the activity.</param>
public sealed record ActivityContext(WorkItem WorkItem, bool IsRunning)
{
    /// <summary>
    ///  Gets the role of the activity's workflow step, or <see langword="null"/> when the activity
    ///  has no step or its step has no role. Step names and the legacy <c>IsInReview</c> flag are
    ///  never consulted.
    /// </summary>
    public WorkflowStepRole? Role => this.WorkItem.WorkflowStep?.Role;
}

/// <summary>
///  Defines one activity menu item: its label, its action key and the rule that decides when it
///  is visible.
/// </summary>
/// <param name="Key">
///  The action key.</param>
/// <param name="Text">
///  The display text.</param>
/// <param name="Icon">
///  The icon name.</param>
/// <param name="Rule">
///  The visibility rule.</param>
public sealed record ActivityMenuItemDefinition(
    string Key,
    string Text,
    string Icon,
    Func<ActivityContext, IActivityCapabilityPolicy, bool> Rule)
{
    /// <summary>
    ///  Determines whether the item is visible for the activity.
    /// </summary>
    /// <param name="context">
    ///  The activity state.</param>
    /// <param name="policy">
    ///  The capability policy.</param>
    /// <returns>
    ///  <see langword="true"/> when the item applies.</returns>
    public bool IsVisible(ActivityContext context, IActivityCapabilityPolicy policy) => this.Rule(context, policy);
}

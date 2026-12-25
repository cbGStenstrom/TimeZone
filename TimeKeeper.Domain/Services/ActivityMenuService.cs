using TimeKeeper.Domain.Enums;
using TimeKeeper.Domain.Models;
using TimeKeeper.Domain.Services.Interfaces;
namespace TimeKeeper.Domain.Services;

/// <summary>
///  Defines the activity menu items and evaluates their visibility rules through the
///  <see cref="IActivityCapabilityPolicy"/>.
/// </summary>
/// <param name="policy">
///  The capability policy.</param>
public class ActivityMenuService(IActivityCapabilityPolicy policy) : IActivityMenuService
{
    #region properties/fields

    /// <summary>
    ///  The item definitions in menu order. Adding an item means adding a definition here.
    /// </summary>
    private static readonly IReadOnlyList<ActivityMenuItemDefinition> Definitions =
    [
        new(ActivityMenuKeys.Reactivate, "Reactivate", "undo",
            (c, p) => p.SupportsSoftwareLifecycle(c.WorkItem) && !c.IsRunning && c.Role == WorkflowStepRole.InReview),
        new(ActivityMenuKeys.ReactivateAndBeginWork, "Reactivate and Begin Work", "play_arrow",
            (c, p) => p.SupportsSoftwareLifecycle(c.WorkItem) && !c.IsRunning && c.Role == WorkflowStepRole.InReview),
        new(ActivityMenuKeys.BeginWork, "Begin Work", "play_arrow",
            (c, p) => p.SupportsSoftwareLifecycle(c.WorkItem) && !c.IsRunning && c.Role == WorkflowStepRole.Queued),
        new(ActivityMenuKeys.ResumeWork, "Resume Work", "play_arrow",
            (c, p) => p.SupportsSoftwareLifecycle(c.WorkItem) && !c.IsRunning && c.Role == WorkflowStepRole.InProgress),
        new(ActivityMenuKeys.SubmitPr, "Submit PR", "fact_check",
            (c, p) => p.SupportsSoftwareLifecycle(c.WorkItem) && !c.IsRunning && c.Role == WorkflowStepRole.InProgress),
        new(ActivityMenuKeys.EndWork, "End Work", "stop",
            (c, p) => c.IsRunning && (p.SupportsSoftwareLifecycle(c.WorkItem) || p.SupportsTimeOff(c.WorkItem))),
        new(ActivityMenuKeys.SubmitPrAndEndWork, "Submit PR and End Work", "fact_check",
            (c, p) => c.IsRunning && p.SupportsSoftwareLifecycle(c.WorkItem)),
        new(ActivityMenuKeys.Attend, "Attend", "groups", (c, p) => !c.IsRunning && p.SupportsAttendance(c.WorkItem)),
        new(ActivityMenuKeys.Leave, "Leave", "logout", (c, p) => c.IsRunning && p.SupportsAttendance(c.WorkItem)),
        new(ActivityMenuKeys.TakeNow, "Take Now", "beach_access", (c, p) => !c.IsRunning && p.SupportsTimeOff(c.WorkItem)),
        new(ActivityMenuKeys.ViewNotes, "View Notes", "notes", (_, _) => true)
    ];
    #endregion properties/fields

    #region IActivityMenuService Members

    /// <inheritdoc/>
    public IReadOnlyList<ActivityMenuItemDefinition> GetVisibleItems(ActivityContext context)
    {
        return Definitions.Where(d => d.IsVisible(context, policy)).ToList();
    }

    /// <inheritdoc/>
    public bool IsAllowed(string key, ActivityContext context)
    {
        var definition = Definitions.FirstOrDefault(d => d.Key == key);
        return definition != null && definition.IsVisible(context, policy);
    }

    #endregion IActivityMenuService Members
}

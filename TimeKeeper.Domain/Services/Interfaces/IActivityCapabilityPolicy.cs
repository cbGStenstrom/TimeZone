using TimeKeeper.Domain.Models;
namespace TimeKeeper.Domain.Services.Interfaces;

/// <summary>
///  The single place that maps an Activity's Category Kind to behavior.
/// </summary>
public interface IActivityCapabilityPolicy
{
    /// <summary>
    ///  Gets whether the software lifecycle (for example code review and release items) applies
    ///  to the activity. Fails closed when the activity has no type, category or kind.
    /// </summary>
    /// <param name="activity">
    ///  The activity to check.</param>
    /// <returns>
    ///  <see langword="true"/> only when the activity's category Kind is Code.</returns>
    bool SupportsSoftwareLifecycle(WorkItem? activity);

    /// <summary>
    ///  Gets whether the activity is attended rather than worked on. Fails closed when the activity
    ///  has no type, category or kind.
    /// </summary>
    /// <param name="activity">
    ///  The activity to check.</param>
    /// <returns>
    ///  <see langword="true"/> only when the activity's category Kind is Meeting.</returns>
    bool SupportsAttendance(WorkItem? activity);

    /// <summary>
    ///  Gets whether the activity is time off that can be taken. Fails closed when the activity
    ///  has no type, category or kind.
    /// </summary>
    /// <param name="activity">
    ///  The activity to check.</param>
    /// <returns>
    ///  <see langword="true"/> only when the activity's category Kind is TimeOff.</returns>
    bool SupportsTimeOff(WorkItem? activity);
}

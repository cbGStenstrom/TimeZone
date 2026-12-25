using TimeKeeper.Domain.Enums;
using TimeKeeper.Domain.Models;
using TimeKeeper.Domain.Services.Interfaces;
namespace TimeKeeper.Domain.Services;

public class ActivityCapabilityPolicy : IActivityCapabilityPolicy
{
    /// <inheritdoc/>
    public bool SupportsSoftwareLifecycle(WorkItem? activity) => GetKind(activity) == CategoryKind.Code;

    /// <inheritdoc/>
    public bool SupportsAttendance(WorkItem? activity) => GetKind(activity) == CategoryKind.Meeting;

        /// <inheritdoc/>
        public bool SupportsTimeOff(WorkItem? activity) => GetKind(activity) == CategoryKind.TimeOff;

    /// <summary>
    ///  Gets the Kind of the activity's category, or <see langword="null"/> when the activity has
    ///  no type, category or a recognized kind.
    /// </summary>
    /// <param name="activity">
    ///  The activity to inspect.</param>
    /// <returns>
    ///  The kind, or <see langword="null"/>.</returns>
    private static CategoryKind? GetKind(WorkItem? activity)
    {
        var id = activity?.Type?.CategoryKindId;
        return id.HasValue && Enum.IsDefined(typeof(CategoryKind), id.Value) ? (CategoryKind)id.Value : null;
    }
}

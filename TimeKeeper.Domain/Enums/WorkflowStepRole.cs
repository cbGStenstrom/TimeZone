namespace TimeKeeper.Domain.Enums;

/// <summary>
///  The fixed roles available to workflow steps. Values match the IDs seeded in
///  dbo.WorkflowStepRoles.
/// </summary>
public enum WorkflowStepRole
{
    /// <summary>
    ///  Represents work waiting to be started.
    /// </summary>
    Queued = 1,

    /// <summary>
    ///  Represents work currently in progress.
    /// </summary>
    InProgress = 2,

    /// <summary>
    ///  Represents work awaiting review.
    /// </summary>
    InReview = 3,

    /// <summary>
    ///  Represents work being tested.
    /// </summary>
    InTest = 4,

    /// <summary>
    ///  Represents completed work.
    /// </summary>
    Done = 5,

    /// <summary>
    ///  Represents work that was cancelled.
    /// </summary>
    Cancelled = 6
}

/// <summary>
///  A role and its user-facing label for workflow step editing.
/// </summary>
/// <param name="Role">
///  The assigned role.</param>
/// <param name="Name">
///  The label shown to users.</param>
public record WorkflowStepRoleOption(WorkflowStepRole Role, string Name);

/// <summary>
///  Provides the fixed role choices available to workflow steps.
/// </summary>
public static class WorkflowStepRoles
{
    #region properties

    /// <summary>
    ///  Gets the role choices in their display order.
    /// </summary>
    public static IReadOnlyList<WorkflowStepRoleOption> Options { get; } =
    [
        new(WorkflowStepRole.Cancelled, "Cancelled"),
        new(WorkflowStepRole.Done, "Done"),
        new(WorkflowStepRole.InProgress, "In Progress"),
        new(WorkflowStepRole.InReview, "In Review"),
        new(WorkflowStepRole.InTest, "In Test"),
        new(WorkflowStepRole.Queued, "Queued")
    ];

    #endregion properties
}

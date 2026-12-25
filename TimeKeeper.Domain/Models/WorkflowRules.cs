using TimeKeeper.Domain.Enums;

namespace TimeKeeper.Domain.Models;

/// <summary>
///  Pure rules for choosing and validating the workflow step of an activity.
/// </summary>
public static class WorkflowRules
{
    #region public

    /// <summary>
    ///  Finds the steps that have the given role.
    /// </summary>
    /// <param name="steps">
    ///  The workflow steps, or <see langword="null"/> when there is no workflow.</param>
    /// <param name="role">
    ///  The role to find.</param>
    /// <returns>
    ///  The steps with the role; empty when none have it.</returns>
    public static IReadOnlyList<WorkflowStep> FindStepsByRole(IEnumerable<WorkflowStep>? steps, WorkflowStepRole role)
    {
        return steps?.Where(s => s.Role == role).ToList() ?? [];
    }

    /// <summary>
    ///  Determines whether a step has the InReview role.
    /// </summary>
    /// <param name="step">
    ///  The step to test, or <see langword="null"/>.</param>
    /// <returns>
    ///  <see langword="true"/> when the step has the InReview role.</returns>
    public static bool IsReviewStep(WorkflowStep? step)
    {
        return step?.Role == WorkflowStepRole.InReview;
    }

    /// <summary>
    ///  Resolves the <c>IsInReview</c> flag an activity must have after being placed on a step.
    /// </summary>
    /// <remarks>
    ///  With a step the role is authoritative: InReview gives <see langword="true"/>, anything else
    ///  gives <see langword="false"/>. Without a step the current value is kept.</remarks>
    /// <param name="step">
    ///  The step the activity is placed on, or <see langword="null"/>.</param>
    /// <param name="currentIsInReview">
    ///  The current flag value.</param>
    /// <returns>
    ///  The flag value to save.</returns>
    public static bool ResolveIsInReview(WorkflowStep? step, bool currentIsInReview)
    {
        return step == null ? currentIsInReview : IsReviewStep(step);
    }

    /// <summary>
    ///  Chooses the step an existing activity is automatically placed in.
    /// </summary>
    /// <remarks>
    ///  A closed activity maps to the last step; an activity in review maps to the selected or
    ///  unique InReview role step, falling back to the first step whose name contains "review"
    ///  (case-insensitive) only when no InReview role is assigned; anything else maps to the first
    ///  step.</remarks>
    /// <param name="orderedSteps">
    ///  The workflow steps ordered by sort order.</param>
    /// <param name="isOpen">
    ///  Whether the activity is open.</param>
    /// <param name="isInReview">
    ///  Whether the activity is in review.</param>
    /// <param name="selectedInReviewStepId">
    ///  The selected destination when multiple steps have the InReview role.</param>
    /// <returns>
    ///  The chosen step, or <see langword="null"/> when there are no steps.</returns>
    public static WorkflowStep? MapLegacyStatus(
        IReadOnlyList<WorkflowStep> orderedSteps,
        bool isOpen,
        bool isInReview,
        int? selectedInReviewStepId = null)
    {
        if (orderedSteps.Count == 0) return null;
        if (!isOpen) return orderedSteps[^1];

        if (isInReview)
        {
            var roleSteps = orderedSteps.Where(s => s.Role == WorkflowStepRole.InReview).ToList();
            if (selectedInReviewStepId is int selectedStepId)
            {
                return roleSteps.FirstOrDefault(s => s.Id == selectedStepId) ??
                       throw new InvalidOperationException("The selected In Review step does not belong to this workflow.");
            }

            if (roleSteps.Count > 1)
            {
                throw new InvalidOperationException("Select an In Review step because this workflow has multiple In Review steps.");
            }

            if (roleSteps.Count == 1) return roleSteps[0];

            var review = orderedSteps.FirstOrDefault(s => s.Name.Contains("review", StringComparison.OrdinalIgnoreCase));
            if (review != null) return review;
        }

        return orderedSteps[0];
    }

    /// <summary>
    ///  Resolves the step an activity must have given its type's workflow.
    /// </summary>
    /// <param name="orderedSteps">
    ///  The steps of the type's workflow ordered by sort order, or <see langword="null"/> when the
    ///  type has no workflow.</param>
    /// <param name="suppliedStepId">
    ///  The step supplied by the caller, if any.</param>
    /// <returns>
    ///  The step id to store: <see langword="null"/> without a workflow, the supplied step when it
    ///  belongs to the workflow, otherwise the first step when none was supplied.</returns>
    /// <exception cref="InvalidOperationException">
    ///  Thrown when a step is supplied for a type without a workflow or does not belong to the
    ///  workflow.</exception>
    public static int? ResolveStep(IReadOnlyList<WorkflowStep>? orderedSteps, int? suppliedStepId)
    {
        if (orderedSteps == null)
        {
            if (suppliedStepId != null)
            {
                throw new InvalidOperationException("This Activity Type has no workflow, so the activity cannot have a step.");
            }

            return null;
        }

        if (suppliedStepId == null) return orderedSteps.Count == 0 ? null : orderedSteps[0].Id;

        if (orderedSteps.All(s => s.Id != suppliedStepId))
        {
            throw new InvalidOperationException("The selected step does not belong to the Activity Type's workflow.");
        }

        return suppliedStepId;
    }

    #endregion public
}

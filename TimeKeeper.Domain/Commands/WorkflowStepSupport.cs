using Microsoft.EntityFrameworkCore;
using TimeKeeper.DataAccess.Entities;
using TimeKeeper.Domain.Utilities.Mappers;
namespace TimeKeeper.Domain.Commands;

/// <summary>
///  Shared helpers for loading workflow steps and recording activity step history.
/// </summary>
internal static class WorkflowStepSupport
{
    #region public

    /// <summary>
    ///  Adds a history row for an activity step change when the step actually changed.
    /// </summary>
    /// <param name="ctx">
    ///  The database context.</param>
    /// <param name="workItemId">
    ///  The activity identifier.</param>
    /// <param name="fromStepId">
    ///  The previous step, if any.</param>
    /// <param name="toStepId">
    ///  The new step, if any.</param>
    /// <param name="user">
    ///  The user name responsible for the change.</param>
    /// <param name="timeEntryId">
    ///  The time entry that caused the change, if any. It is stored without a foreign key.</param>
    public static void AddHistory(TimeKeeperDbContext ctx, int workItemId, int? fromStepId, int? toStepId, string user, int? timeEntryId = null)
    {
        if (fromStepId == toStepId) return;

        ctx.WorkItemWorkflowStepHistory.Add(new WorkItemWorkflowStepHistory
        {
            WorkItemId = workItemId,
            FromWorkflowStepId = fromStepId,
            ToWorkflowStepId = toStepId,
            ChangedUtc = DateTime.UtcNow,
            ChangedBy = string.IsNullOrWhiteSpace(user) ? "AUTO" : user,
            TimeEntryId = timeEntryId
        });
    }

    /// <summary>
    ///  Validates a step requested through a time entry against the workflow of the activity's type.
    /// </summary>
    /// <param name="ctx">
    ///  The database context.</param>
    /// <param name="workItemId">
    ///  The activity the time entry belongs to.</param>
    /// <param name="requestedStepId">
    ///  The requested step, or <see langword="null"/> for no change.</param>
    /// <param name="cToken">
    ///  A token to monitor for cancellation.</param>
    /// <returns>
    ///  The validated step, or <see langword="null"/> when no change was requested.</returns>
    /// <exception cref="InvalidOperationException">
    ///  Thrown when the activity does not exist, its type has no workflow, or the step does not
    ///  belong to the workflow.</exception>
    public static async Task<int?> ResolveRequestedStep(TimeKeeperDbContext ctx, int workItemId, int? requestedStepId, CancellationToken cToken)
    {
        if (requestedStepId == null) return null;

        var found = await ctx.WorkItems.AsNoTracking().Where(w => w.Id == workItemId)
            .Select(w => new { w.Type!.WorkflowId }).FirstOrDefaultAsync(cToken);
        if (found == null) throw new InvalidOperationException("The Activity for this time entry was not found.");

        var steps = await LoadSteps(ctx, found.WorkflowId, cToken);
        return Models.WorkflowRules.ResolveStep(steps, requestedStepId);
    }

    /// <summary>
    ///  Moves an activity to a validated step, keeps its <c>IsInReview</c> flag consistent with the\r\n    ///  step role and records the history row for the time entry that
    ///  caused it. Call after the time entry has been saved so its identifier is known; the caller
    ///  saves the context.
    /// </summary>
    /// <param name="ctx">
    ///  The database context.</param>
    /// <param name="workItemId">
    ///  The activity to move.</param>
    /// <param name="stepId">
    ///  The validated step.</param>
    /// <param name="timeEntryId">
    ///  The saved time entry.</param>
    /// <param name="user">
    ///  The user name responsible for the change.</param>
    /// <param name="cToken">
    ///  A token to monitor for cancellation.</param>
    public static async Task ApplyTimeEntryStep(TimeKeeperDbContext ctx, int workItemId, int stepId, int timeEntryId, string user, CancellationToken cToken)
    {
        var workItem = await ctx.WorkItems.FirstAsync(w => w.Id == workItemId, cToken);
        var previous = workItem.WorkflowStepId;
        var step = await ctx.WorkflowSteps.AsNoTracking().FirstAsync(s => s.Id == stepId, cToken);
        workItem.IsInReview = Models.WorkflowRules.ResolveIsInReview(step.MapEntityToDomain(), workItem.IsInReview);
        if (previous == stepId) return;

        workItem.WorkflowStepId = stepId;
        workItem.UpdatedDate = DateTime.UtcNow;
        workItem.UpdatedBy = string.IsNullOrWhiteSpace(user) ? workItem.UpdatedBy : user;
        AddHistory(ctx, workItemId, previous, stepId, user, timeEntryId);
    }

    /// <summary>
    ///  Loads the steps of a workflow ordered by sort order.
    /// </summary>
    /// <param name="ctx">
    ///  The database context.</param>
    /// <param name="workflowId">
    ///  The workflow identifier, or <see langword="null"/> for no workflow.</param>
    /// <param name="cToken">
    ///  A token to monitor for cancellation.</param>
    /// <returns>
    ///  The ordered steps, or <see langword="null"/> when there is no workflow.</returns>
    public static async Task<List<Models.WorkflowStep>?> LoadSteps(TimeKeeperDbContext ctx, int? workflowId, CancellationToken cToken)
    {
        if (workflowId == null) return null;

        var steps = await ctx.WorkflowSteps.AsNoTracking().Where(s => s.WorkflowId == workflowId)
            .OrderBy(s => s.SortOrder).ToListAsync(cToken);
        return steps.Select(s => s.MapEntityToDomain()).ToList();
    }

    #endregion public
}

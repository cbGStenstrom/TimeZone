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
    public static void AddHistory(TimeKeeperDbContext ctx, int workItemId, int? fromStepId, int? toStepId, string user)
    {
        if (fromStepId == toStepId) return;

        ctx.WorkItemWorkflowStepHistory.Add(new WorkItemWorkflowStepHistory
        {
            WorkItemId = workItemId,
            FromWorkflowStepId = fromStepId,
            ToWorkflowStepId = toStepId,
            ChangedUtc = DateTime.UtcNow,
            ChangedBy = string.IsNullOrWhiteSpace(user) ? "AUTO" : user
        });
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

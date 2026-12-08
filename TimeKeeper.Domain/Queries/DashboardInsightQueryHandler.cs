using MediatR;
using Microsoft.EntityFrameworkCore;
using TimeKeeper.DataAccess.Entities;
using TimeKeeper.Domain.Models.DTOs;
using TimeKeeper.Domain.Utilities;

namespace TimeKeeper.Domain.Queries;

/// <summary>
///  Answers the dashboard insight queries.
/// </summary>
/// <param name="dbCtx">The database context.</param>
public class DashboardInsightQueryHandler(TimeKeeperDbContext dbCtx) :
                                    IRequestHandler<GetDashboardTimeSlices, List<DashboardTimeSliceDto>>,
                                    IRequestHandler<GetStepMovementCount, int>
{
    #region dependencies

    /// <summary>
    ///  Gets the database context.
    /// </summary>
    private TimeKeeperDbContext DbCtx { get; } = dbCtx;

    #endregion dependencies

    #region data

    /// <summary>
    ///  Returns at-work time per activity per local start day. Open entries count elapsed time.
    /// </summary>
    /// <param name="request">The query.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The slices.</returns>
    public async Task<List<DashboardTimeSliceDto>> Handle(GetDashboardTimeSlices request,
                                                          CancellationToken cancellationToken)
    {
        (DateTime start, DateTime end) = GetUtcRange(request.StartDate, request.EndDate);
        DateTime now = DateTime.UtcNow;

        // WHAT: Select at-work entries by start time, then bucket them by local start day in memory.
        // WHY:  SQL cannot compute the local calendar day portably.
        var entries = await (
            from time in this.DbCtx.TimeEntries
            where time.StartWork >= start && time.StartWork < end && !time.WorkItem.ExcludeFromRollup
            select new
            {
                time.StartWork,
                time.EndWork,
                time.WorkItemId,
                time.WorkItem.Title,
                ProjectKey = time.WorkItem.Project.Key,
                time.WorkItem.ActivityNumber
            }).ToListAsync(cancellationToken);

        return [.. entries.Select(e => new DashboardTimeSliceDto(
            DateOnly.FromDateTime(e.StartWork!.Value.ConvertUtcToLocal()),
            e.WorkItemId,
            BuildName(e.ProjectKey, e.ActivityNumber, e.Title),
            (int)Math.Max(0, Math.Round(((e.EndWork ?? now) - e.StartWork.Value).TotalMinutes)))) ];
    }

    /// <summary>
    ///  Counts distinct activities of a type whose most recent step change is inside the range and
    ///  lands on the named step of the type's own workflow.
    /// </summary>
    /// <param name="request">The query.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The count.</returns>
    public async Task<int> Handle(GetStepMovementCount request, CancellationToken cancellationToken)
    {
        (DateTime start, DateTime end) = GetUtcRange(request.StartDate, request.EndDate);
        var history = this.DbCtx.WorkItemWorkflowStepHistory;

        return await (
            from change in history
            where !history.Any(other => other.WorkItemId == change.WorkItemId &&
                                        (other.ChangedUtc > change.ChangedUtc ||
                                         (other.ChangedUtc == change.ChangedUtc && other.Id > change.Id)))
            where change.ChangedUtc >= start && change.ChangedUtc < end
            join step in this.DbCtx.WorkflowSteps on change.ToWorkflowStepId equals step.Id
            join item in this.DbCtx.WorkItems on change.WorkItemId equals item.Id
            where step.Name == request.StepName && item.Type.Name == request.ActivityTypeName &&
                  step.WorkflowId == item.Type.WorkflowId
            select change.WorkItemId).Distinct().CountAsync(cancellationToken);
    }

    #endregion data

    #region private

    /// <summary>
    ///  Builds an activity display name.
    /// </summary>
    /// <param name="projectKey">The project key.</param>
    /// <param name="activityNumber">The activity number.</param>
    /// <param name="title">The title.</param>
    /// <returns>The name.</returns>
    private static string BuildName(string projectKey, string? activityNumber, string title)
    {
        string id = string.IsNullOrWhiteSpace(activityNumber) ? projectKey : $"{projectKey}-{activityNumber}";
        return $"{id} {title}".Trim();
    }

    /// <summary>
    ///  Converts inclusive local dates to a half-open UTC range.
    /// </summary>
    /// <param name="startDate">The first local date.</param>
    /// <param name="endDate">The last local date.</param>
    /// <returns>The UTC start (inclusive) and end (exclusive).</returns>
    private static (DateTime Start, DateTime End) GetUtcRange(DateOnly startDate, DateOnly endDate)
    {
        DateTime start = startDate.ToDateTime(TimeOnly.MinValue).ConvertLocalToUtc();
        DateTime end = endDate.AddDays(1).ToDateTime(TimeOnly.MinValue).ConvertLocalToUtc();
        return (start, end);
    }

    #endregion private
}

/// <summary>
///  Returns the at-work time slices for the inclusive local date range.
/// </summary>
/// <param name="StartDate">The first local date.</param>
/// <param name="EndDate">The last local date.</param>
public record GetDashboardTimeSlices(DateOnly StartDate, DateOnly EndDate) : IRequest<List<DashboardTimeSliceDto>>;

/// <summary>
///  Returns the number of activities that most recently moved to a step inside the date range.
/// </summary>
/// <param name="StartDate">The first local date.</param>
/// <param name="EndDate">The last local date.</param>
/// <param name="ActivityTypeName">The activity type name.</param>
/// <param name="StepName">The workflow step name.</param>
public record GetStepMovementCount(DateOnly StartDate, DateOnly EndDate, string ActivityTypeName, string StepName)
    : IRequest<int>;

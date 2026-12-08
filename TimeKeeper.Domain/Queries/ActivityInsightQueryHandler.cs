using MediatR;
using Microsoft.EntityFrameworkCore;
using TimeKeeper.DataAccess.Entities;
using TimeKeeper.Domain.Models.DTOs;
using TimeKeeper.Domain.Utilities;

namespace TimeKeeper.Domain.Queries;

/// <summary>
///  Builds the <see cref="ActivityInsightSummaryDto"/> from time entries.
/// </summary>
/// <param name="dbCtx">The database context.</param>
public class ActivityInsightQueryHandler(TimeKeeperDbContext dbCtx) :
                                    IRequestHandler<GetActivityInsightSummary, ActivityInsightSummaryDto>
{
    #region constants

    /// <summary>
    ///  The maximum characters kept from a single accomplishment.
    /// </summary>
    private const int MaxAccomplishmentLength = 500;

    #endregion constants

    #region dependencies

    /// <summary>
    ///  Gets the database context.
    /// </summary>
    private TimeKeeperDbContext DbCtx { get; } = dbCtx;

    #endregion dependencies

    #region data

    /// <summary>
    ///  Returns precise-minute totals for the date range. Entries are selected by start time.
    /// </summary>
    /// <param name="request">The query.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The summary.</returns>
    public async Task<ActivityInsightSummaryDto> Handle(GetActivityInsightSummary request,
                                                        CancellationToken cancellationToken)
    {
        DateTime start = request.StartDate.ConvertLocalToUtc();
        DateTime end = request.EndDate.ConvertLocalToUtc();
        string[] nonWork = (request.NonWorkActivityTypeNames ?? []).ToArray();

        // WHAT: Project each entry to its precise minutes; PTO/holiday detection happens in SQL.
        // WHY:  Daily buckets use the local calendar day, which SQL cannot compute portably.
        var entries = await (
            from time in this.DbCtx.TimeEntries
            where time.StartWork >= start && time.StartWork <= end
            select new
            {
                time.StartWork,
                IsOpenEntry = time.EndWork == null,
                time.WorkItem.IsBillable,
                IsNonWork = nonWork.Contains(time.WorkItem.Type.Name),
                ProjectKey = time.WorkItem.Project.Key,
                Minutes = EF.Functions.DateDiffMinute(time.StartWork, time.EndWork) ?? 0
            }).ToListAsync(cancellationToken);

        var topItems = await (
            from time in this.DbCtx.TimeEntries
            where time.StartWork >= start && time.StartWork <= end && time.EndWork != null &&
                  !nonWork.Contains(time.WorkItem.Type.Name)
            group time by new
            {
                time.WorkItem.Id,
                time.WorkItem.IsOpen,
                time.WorkItem.IsBillable,
                time.WorkItem.IsInReview,
                time.WorkItem.Title,
                ProjectKey = time.WorkItem.Project.Key,
                time.WorkItem.ActivityNumber
            } into g
            orderby g.Sum(x => EF.Functions.DateDiffMinute(x.StartWork, x.EndWork) ?? 0) descending
            select new ActivityInsightWorkItemDto
            {
                ActivityNumber = g.Key.ActivityNumber,
                IsBillable = g.Key.IsBillable,
                IsInReview = g.Key.IsInReview,
                IsOpen = g.Key.IsOpen,
                ProjectKey = g.Key.ProjectKey,
                Title = g.Key.Title,
                Minutes = g.Sum(x => EF.Functions.DateDiffMinute(x.StartWork, x.EndWork) ?? 0)
            }).Take(request.MaxWorkItems).ToListAsync(cancellationToken);

        var summary = new ActivityInsightSummaryDto
        {
            StartDate = DateOnly.FromDateTime(request.StartDate),
            EndDate = DateOnly.FromDateTime(request.EndDate),
            EntryCount = entries.Count,
            OpenEntryCount = entries.Count(e => e.IsOpenEntry),
            TotalMinutes = entries.Sum(e => e.Minutes),
            NonWorkMinutes = entries.Where(e => e.IsNonWork).Sum(e => e.Minutes),
            BillableMinutes = entries.Where(e => !e.IsNonWork && e.IsBillable).Sum(e => e.Minutes),
            NonBillableMinutes = entries.Where(e => !e.IsNonWork && !e.IsBillable).Sum(e => e.Minutes),
            TopWorkItems = topItems,
            DailyTotals = entries
                .GroupBy(e => DateOnly.FromDateTime(e.StartWork!.Value.ConvertUtcToLocal()))
                .OrderBy(g => g.Key)
                .Select(g => new ActivityInsightDailyTotalDto
                {
                    Date = g.Key,
                    TotalMinutes = g.Sum(e => e.Minutes),
                    WorkMinutes = g.Where(e => !e.IsNonWork).Sum(e => e.Minutes)
                }).ToList(),
            ProjectTotals = entries
                .Where(e => !e.IsNonWork)
                .GroupBy(e => e.ProjectKey)
                .Select(g => new ActivityInsightProjectTotalDto { ProjectKey = g.Key, Minutes = g.Sum(e => e.Minutes) })
                .OrderByDescending(p => p.Minutes)
                .ToList()
        };

        summary.ActiveDayCount = summary.DailyTotals.Count(d => d.WorkMinutes > 0);

        if (request.IncludeAccomplishments && request.MaxAccomplishments > 0)
        {
            summary.Accomplishments = await this.GetAccomplishmentsAsync(request, start, end, nonWork,
                                                                         cancellationToken);
        }

        return summary;
    }

    #endregion data

    #region private

    /// <summary>
    ///  Returns the most recent accomplishments, capped and truncated.
    /// </summary>
    /// <param name="request">The query.</param>
    /// <param name="start">The UTC start.</param>
    /// <param name="end">The UTC end.</param>
    /// <param name="nonWork">The time-away activity type names.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The accomplishments.</returns>
    private async Task<List<ActivityInsightAccomplishmentDto>> GetAccomplishmentsAsync(
        GetActivityInsightSummary request, DateTime start, DateTime end, string[] nonWork,
        CancellationToken cancellationToken)
    {
        var rows = await (
            from time in this.DbCtx.TimeEntries
            where time.StartWork >= start && time.StartWork <= end &&
                  time.Accomplishment != null && time.Accomplishment != "" &&
                  !nonWork.Contains(time.WorkItem.Type.Name)
            orderby time.StartWork descending
            select new
            {
                time.StartWork,
                ProjectKey = time.WorkItem.Project.Key,
                time.WorkItem.ActivityNumber,
                time.Accomplishment
            }).Take(request.MaxAccomplishments).ToListAsync(cancellationToken);

        return rows.Select(r => new ActivityInsightAccomplishmentDto
        {
            Date = DateOnly.FromDateTime(r.StartWork!.Value.ConvertUtcToLocal()),
            ProjectKey = r.ProjectKey,
            ActivityNumber = r.ActivityNumber,
            Text = r.Accomplishment!.Length > MaxAccomplishmentLength
                ? r.Accomplishment[..MaxAccomplishmentLength]
                : r.Accomplishment
        }).ToList();
    }

    #endregion private
}

/// <summary>
///  Returns an <see cref="ActivityInsightSummaryDto"/> for the date range, capped for prompt size.
/// </summary>
/// <param name="StartDate">The local start.</param>
/// <param name="EndDate">The local end (inclusive of the full instant supplied).</param>
/// <param name="MaxWorkItems">The cap on top work items.</param>
/// <param name="MaxAccomplishments">The cap on accomplishments.</param>
/// <param name="IncludeAccomplishments">Whether accomplishment text is read at all.</param>
/// <param name="NonWorkActivityTypeNames">Activity type names treated as PTO/holiday.</param>
public record GetActivityInsightSummary(DateTime StartDate, DateTime EndDate, int MaxWorkItems = 15,
                                        int MaxAccomplishments = 20, bool IncludeAccomplishments = false,
                                        IReadOnlyList<string>? NonWorkActivityTypeNames = null)
    : IRequest<ActivityInsightSummaryDto>;

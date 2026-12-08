using MediatR;
using Microsoft.EntityFrameworkCore;
using TimeKeeper.DataAccess.Entities;
using TimeKeeper.Domain.Utilities.Mappers;
namespace TimeKeeper.Domain.Queries;

/// <summary>
///  Requests workflows with their ordered steps.
/// </summary>
/// <param name="EnabledOnly">
///  <see langword="true"/> to return only enabled workflows.</param>
public record GetWorkflows(bool EnabledOnly = false) : IRequest<List<Models.Workflow>>;

/// <summary>
///  Handles workflow queries.
/// </summary>
/// <param name="ctx">
///  Database context used to read workflows.</param>
public class WorkflowQueryHandler(TimeKeeperDbContext ctx) : IRequestHandler<GetWorkflows, List<Models.Workflow>>
{
    #region public methods

    /// <summary>
    ///  Gets workflows ordered by name, each with its steps ordered by sort order.
    /// </summary>
    /// <param name="request">
    ///  The query request.</param>
    /// <param name="ct">
    ///  A token to monitor for cancellation.</param>
    /// <returns>
    ///  The matching workflows.</returns>
    public async Task<List<Models.Workflow>> Handle(GetWorkflows request, CancellationToken ct)
    {
        var rows = await ctx.Workflows.AsNoTracking().Include(w => w.Steps)
            .Where(w => !request.EnabledOnly || w.IsEnabled)
            .OrderBy(w => w.Name)
            .Select(w => new { Workflow = w, TypeCount = w.WorkItemTypes.Count })
            .ToListAsync(ct);

        return rows.Select(r =>
        {
            var model = r.Workflow.MapEntityToDomain();
            model.ActivityTypeCount = r.TypeCount;
            return model;
        }).ToList();
    }

    #endregion public methods
}

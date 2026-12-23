using MediatR;
using Microsoft.EntityFrameworkCore;
using TimeKeeper.DataAccess.Entities;
using TimeKeeper.Domain.Utilities.Mappers;
namespace TimeKeeper.Domain.Queries;

/// <summary>
///  Requests all Activity Categories with their type and activity counts.
/// </summary>
public record GetActivityCategories() : IRequest<List<Models.ActivityCategory>>;

/// <summary>
///  Handles Activity Category queries.
/// </summary>
/// <param name="ctx">
///  Database context used to read categories.</param>
public class ActivityCategoryQueryHandler(TimeKeeperDbContext ctx) : IRequestHandler<GetActivityCategories, List<Models.ActivityCategory>>
{
    #region public methods

    /// <summary>
    ///  Gets categories ordered by name, each with the number of assigned types and of activities
    ///  belonging to those types.
    /// </summary>
    /// <param name="request">
    ///  The query request.</param>
    /// <param name="ct">
    ///  A token to monitor for cancellation.</param>
    /// <returns>
    ///  The categories.</returns>
    public async Task<List<Models.ActivityCategory>> Handle(GetActivityCategories request, CancellationToken ct)
    {
        var rows = await ctx.ActivityCategories.AsNoTracking()
            .OrderBy(c => c.Name)
            .Select(c => new
            {
                Category = c,
                TypeCount = c.WorkItemTypes.Count,
                ActivityCount = c.WorkItemTypes.SelectMany(t => t.WorkItems).Count()
            })
            .ToListAsync(ct);

        return rows.Select(r =>
        {
            var model = r.Category.MapEntityToDomain();
            model.ActivityTypeCount = r.TypeCount;
            model.ActivityCount = r.ActivityCount;
            return model;
        }).ToList();
    }

    #endregion public methods
}

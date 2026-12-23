using MediatR;
using TimeKeeper.Domain.Commands;
using TimeKeeper.Domain.Models;
using TimeKeeper.Domain.Queries;
using TimeKeeper.Domain.Services.Interfaces;
namespace TimeKeeper.Domain.Services;

public class ActivityCategoryService(IMediator mediator) : IActivityCategoryService
{
    /// <summary>
    ///  Deletes the category with the specified identifier.
    /// </summary>
    /// <param name="id">
    ///  The category identifier.</param>
    /// <returns>
    ///  A task that represents the asynchronous operation.</returns>
    public async Task Delete(int id) => await mediator.Send(new DeleteActivityCategory(id));

    /// <summary>
    ///  Gets all categories with their type and activity counts.
    /// </summary>
    /// <returns>
    ///  A task whose result is the categories ordered by name.</returns>
    public Task<List<ActivityCategory>> GetCategories() => mediator.Send(new GetActivityCategories());

    /// <summary>
    ///  Gets the system-defined Kinds a category can be assigned.
    /// </summary>
    /// <returns>
    ///  A task whose result is the kinds ordered by identifier.</returns>
    public Task<List<ActivityCategoryKind>> GetKinds() => mediator.Send(new GetActivityCategoryKinds());

    /// <summary>
    ///  Saves a category.
    /// </summary>
    /// <param name="model">
    ///  The category to save.</param>
    /// <param name="user">
    ///  The user performing the save.</param>
    /// <returns>
    ///  A task that represents the asynchronous operation.</returns>
    public async Task Save(ActivityCategory model, Laborer user) => await mediator.Send(new SaveActivityCategory(model, user));
}

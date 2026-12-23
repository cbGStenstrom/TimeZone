using TimeKeeper.Domain.Models;
namespace TimeKeeper.Domain.Services.Interfaces;

public interface IActivityCategoryService
{
    Task<List<ActivityCategory>> GetCategories();
    Task Save(ActivityCategory model, Laborer user);
    Task Delete(int id);
}

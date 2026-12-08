using TimeKeeper.Domain.Models;
namespace TimeKeeper.Domain.Services.Interfaces;

public interface IWorkflowService
{
    Task<List<Workflow>> GetWorkflows(bool enabledOnly = false);
    Task Save(Workflow model, Laborer user);
    Task SetEnabled(int id, bool enabled, Laborer user);
    Task Delete(int id);
}

using MediatR;
using TimeKeeper.Domain.Commands;
using TimeKeeper.Domain.Models;
using TimeKeeper.Domain.Queries;
using TimeKeeper.Domain.Services.Interfaces;
namespace TimeKeeper.Domain.Services;

public class WorkflowService(IMediator mediator) : IWorkflowService
{
    /// <summary>
    ///  Deletes the workflow with the specified identifier.
    /// </summary>
    /// <param name="id">
    ///  The workflow identifier.</param>
    /// <returns>
    ///  A task that represents the asynchronous operation.</returns>
    public async Task Delete(int id) => await mediator.Send(new DeleteWorkflow(id));

    /// <summary>
    ///  Gets workflows with their ordered steps.
    /// </summary>
    /// <param name="enabledOnly">
    ///  true to return only enabled workflows.</param>
    /// <returns>
    ///  A task whose result is the list of workflows.</returns>
    public Task<List<Workflow>> GetWorkflows(bool enabledOnly = false) => mediator.Send(new GetWorkflows(enabledOnly));

    /// <summary>
    ///  Saves a workflow and its steps.
    /// </summary>
    /// <param name="model">
    ///  The workflow to save.</param>
    /// <param name="user">
    ///  The user performing the save.</param>
    /// <returns>
    ///  A task that represents the asynchronous operation.</returns>
    public async Task Save(Workflow model, Laborer user) => await mediator.Send(new SaveWorkflow(model, user));

    /// <summary>
    ///  Sets whether a workflow is enabled.
    /// </summary>
    /// <param name="id">
    ///  The workflow identifier.</param>
    /// <param name="enabled">
    ///  The desired state.</param>
    /// <param name="user">
    ///  The user performing the change.</param>
    /// <returns>
    ///  A task that represents the asynchronous operation.</returns>
    public async Task SetEnabled(int id, bool enabled, Laborer user) => await mediator.Send(new SetWorkflowEnabled(id, enabled, user));
}

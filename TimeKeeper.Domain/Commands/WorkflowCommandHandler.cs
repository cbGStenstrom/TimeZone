using MediatR;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using TimeKeeper.DataAccess.Entities;
using TimeKeeper.Domain.Utilities.Mappers;
namespace TimeKeeper.Domain.Commands;

#region handler

/// <summary>
///  Handles commands that create, update, enable or disable, and delete workflows and their steps.
/// </summary>
/// <remarks>
///  Enforces unique workflow names and unique step names and sort orders, blocks deleting steps
///  and workflows that are in use, and renumbers steps transactionally.</remarks>
/// <param name="ctx">
///  Database context used to query and persist workflow data.</param>
public class WorkflowCommandHandler(TimeKeeperDbContext ctx) :
    IRequestHandler<SaveWorkflow, bool>,
    IRequestHandler<SetWorkflowEnabled, bool>,
    IRequestHandler<DeleteWorkflow, bool>
{
    #region constants

    /// <summary>
    ///  Messages raised by the handler.
    /// </summary>
    private static class Messages
    {
        public const string DuplicateName = "A Workflow with this name or a duplicate step name already exists.";
        public const string InUseByType = "Activity Types use this workflow. Remove it from those types first, or disable it instead.";
        public const string NoLongerExists = "Workflow no longer exists. Refresh the list.";
        public const string StaleStep = "A step no longer exists. Refresh the workflow.";
        public const string StepInUse = "Activities are in step '{0}'. Move them to another step before removing it.";
    }

    #endregion constants

    #region public methods

    /// <summary>
    ///  Deletes a workflow and its steps when no Activity Type uses it.
    /// </summary>
    /// <param name="request">
    ///  The delete request.</param>
    /// <param name="cToken">
    ///  A token to monitor for cancellation.</param>
    /// <returns>
    ///  <see langword="true"/> when deleted; <see langword="false"/> when it does not exist.</returns>
    /// <exception cref="InvalidOperationException">
    ///  Thrown when an Activity Type uses the workflow.</exception>
    public async Task<bool> Handle(DeleteWorkflow request, CancellationToken cToken)
    {
        var entity = await ctx.Workflows.Include(w => w.Steps).SingleOrDefaultAsync(w => w.Id == request.Id, cToken);

        if (entity == null) return false;

        if (await ctx.WorkItemTypes.AnyAsync(t => t.WorkflowId == request.Id, cToken))
        {
            throw new InvalidOperationException(Messages.InUseByType);
        }

        await using var transaction = await ctx.Database.BeginTransactionAsync(cToken);
        await this.ReleaseHistory(entity.Steps.Select(s => s.Id).ToList(), cToken);
        ctx.Workflows.Remove(entity);
        await this.Save(cToken);
        await transaction.CommitAsync(cToken);
        return true;
    }

    /// <summary>
    ///  Creates or updates a workflow and synchronizes its steps, renumbering them in list order.
    /// </summary>
    /// <param name="request">
    ///  The save request.</param>
    /// <param name="cToken">
    ///  A token to monitor for cancellation.</param>
    /// <returns>
    ///  <see langword="true"/> when changes are saved.</returns>
    /// <exception cref="InvalidOperationException">
    ///  Thrown when the name is duplicated, a removed step is in use, or the workflow or a step no
    ///  longer exists.</exception>
    public async Task<bool> Handle(SaveWorkflow request, CancellationToken cToken)
    {
        var m = request.Model;
        m.Validate();

        if (await ctx.Workflows.AnyAsync(w => (m.IsNew || w.Id != m.Id) && w.Name == m.Name, cToken))
        {
            throw new InvalidOperationException(Messages.DuplicateName);
        }

        var entity = m.IsNew ? new Workflow() :
                               await ctx.Workflows.Include(w => w.Steps).SingleOrDefaultAsync(w => w.Id == m.Id, cToken) ??
                               throw new InvalidOperationException(Messages.NoLongerExists);
        var now = DateTime.UtcNow;

        if (m.IsNew)
        {
            entity.CreatedDate = now;
            entity.CreatedBy = request.User.Username;
            ctx.Workflows.Add(entity);
        }

        entity.Name = m.Name;
        entity.Description = m.Description;
        entity.IsEnabled = m.IsEnabled;
        entity.UpdatedDate = now;
        entity.UpdatedBy = request.User.Username;

        await using var transaction = await ctx.Database.BeginTransactionAsync(cToken);

        try
        {
            await this.RemoveMissingSteps(entity, m, cToken);

            // WHAT: Park retained steps on temporary negative sort orders and persist, so the final
            //  renumber cannot collide with the unique (WorkflowId, SortOrder) constraint.
            // WHY: Reordering swaps positions, which would violate uniqueness mid-update otherwise.
            var retained = entity.Steps.Where(s => ctx.Entry(s).State != EntityState.Deleted).ToList();
            for (var i = 0; i < retained.Count; i++) retained[i].SortOrder = -(i + 1);
            await this.Save(cToken);

            this.ApplySteps(entity, m, request.User.Username, now);
            await this.Save(cToken);
            await transaction.CommitAsync(cToken);
        }
        catch
        {
            ctx.ChangeTracker.Clear();
            throw;
        }

        m.Id = entity.Id;
        m.IsNew = false;
        m.Steps = entity.Steps.OrderBy(s => s.SortOrder).Select(s => s.MapEntityToDomain()).ToList();
        return true;
    }

    /// <summary>
    ///  Sets whether a workflow is enabled.
    /// </summary>
    /// <param name="request">
    ///  The request.</param>
    /// <param name="cToken">
    ///  A token to monitor for cancellation.</param>
    /// <returns>
    ///  <see langword="true"/> when the state changed; otherwise <see langword="false"/>.</returns>
    /// <exception cref="InvalidOperationException">
    ///  Thrown when the workflow no longer exists.</exception>
    public async Task<bool> Handle(SetWorkflowEnabled request, CancellationToken cToken)
    {
        var entity = await ctx.Workflows.SingleOrDefaultAsync(w => w.Id == request.Id, cToken) ??
                     throw new InvalidOperationException(Messages.NoLongerExists);

        if (entity.IsEnabled == request.Enabled) return false;

        entity.IsEnabled = request.Enabled;
        entity.UpdatedDate = DateTime.UtcNow;
        entity.UpdatedBy = request.User.Username;
        await this.Save(cToken);
        return true;
    }

    #endregion public methods

    #region helper methods

    /// <summary>
    ///  Updates retained steps, adds new ones, and assigns sort orders from list position.
    /// </summary>
    /// <param name="entity">
    ///  The workflow entity.</param>
    /// <param name="model">
    ///  The workflow model holding the desired steps.</param>
    /// <param name="user">
    ///  The user name for audit fields.</param>
    /// <param name="now">
    ///  The audit timestamp.</param>
    private void ApplySteps(Workflow entity, Models.Workflow model, string user, DateTime now)
    {
        for (var i = 0; i < model.Steps.Count; i++)
        {
            var step = model.Steps[i];
            var stepEntity = step.Id == 0 ? null : entity.Steps.Single(s => s.Id == step.Id);
            var roleId = step.Role.HasValue ? (int?)step.Role.Value : null;

            if (stepEntity == null)
            {
                stepEntity = new WorkflowStep { CreatedDate = now, CreatedBy = user };
                entity.Steps.Add(stepEntity);
            }

            if (stepEntity.Name != step.Name || stepEntity.SortOrder != i + 1 ||
                stepEntity.WorkflowStepRoleId != roleId)
            {
                stepEntity.UpdatedDate = now;
                stepEntity.UpdatedBy = user;
            }

            stepEntity.Name = step.Name;
            stepEntity.WorkflowStepRoleId = roleId;
            stepEntity.SortOrder = i + 1;
        }
    }

    /// <summary>
    ///  Removes steps that are not in the model, blocking removal when activities are in them.
    /// </summary>
    /// <param name="entity">
    ///  The workflow entity with its steps loaded.</param>
    /// <param name="model">
    ///  The workflow model holding the desired steps.</param>
    /// <param name="cToken">
    ///  A token to monitor for cancellation.</param>
    /// <exception cref="InvalidOperationException">
    ///  Thrown when a removed step is in use or a model step is unknown.</exception>
    private async Task RemoveMissingSteps(Workflow entity, Models.Workflow model, CancellationToken cToken)
    {
        var keep = model.Steps.Where(s => s.Id != 0).Select(s => s.Id).ToHashSet();

        if (keep.Any(id => entity.Steps.All(s => s.Id != id)))
        {
            throw new InvalidOperationException(Messages.StaleStep);
        }

        var removed = entity.Steps.Where(s => !keep.Contains(s.Id)).ToList();

        foreach (var step in removed)
        {
            if (await ctx.WorkItems.AnyAsync(w => w.WorkflowStepId == step.Id, cToken))
            {
                throw new InvalidOperationException(string.Format(Messages.StepInUse, step.Name));
            }
        }

        await this.ReleaseHistory(removed.Select(s => s.Id).ToList(), cToken);
        ctx.WorkflowSteps.RemoveRange(removed);
    }

    /// <summary>
    ///  Clears history references to steps that are about to be deleted.
    /// </summary>
    /// <remarks>
    ///  History rows are kept; only their step references become null.</remarks>
    /// <param name="stepIds">
    ///  The step identifiers being deleted.</param>
    /// <param name="cToken">
    ///  A token to monitor for cancellation.</param>
    private async Task ReleaseHistory(List<int> stepIds, CancellationToken cToken)
    {
        if (stepIds.Count == 0) return;

        await ctx.WorkItemWorkflowStepHistory.Where(h => h.FromWorkflowStepId != null && stepIds.Contains(h.FromWorkflowStepId.Value))
            .ExecuteUpdateAsync(s => s.SetProperty(h => h.FromWorkflowStepId, (int?)null), cToken);
        await ctx.WorkItemWorkflowStepHistory.Where(h => h.ToWorkflowStepId != null && stepIds.Contains(h.ToWorkflowStepId.Value))
            .ExecuteUpdateAsync(s => s.SetProperty(h => h.ToWorkflowStepId, (int?)null), cToken);
    }

    /// <summary>
    ///  Persists pending changes, translating constraint violations to friendly errors.
    /// </summary>
    /// <param name="ct">
    ///  A token to monitor for cancellation.</param>
    /// <exception cref="InvalidOperationException">
    ///  Thrown for duplicate names or references that block the change.</exception>
    private async Task Save(CancellationToken ct)
    {
        try
        {
            await ctx.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException sql && (sql.Number == 2601 || sql.Number == 2627 || sql.Number == 547))
        {
            ctx.ChangeTracker.Clear();
            throw new InvalidOperationException(sql.Number == 547 ? Messages.InUseByType : Messages.DuplicateName, ex);
        }
        catch
        {
            ctx.ChangeTracker.Clear();
            throw;
        }
    }

    #endregion helper methods
}

#endregion handler

/// <summary>
///  Requests deletion of a workflow.
/// </summary>
/// <param name="Id">
///  The workflow identifier.</param>
public record DeleteWorkflow(int Id) : IRequest<bool>;

/// <summary>
///  Requests saving a workflow and its ordered steps.
/// </summary>
/// <param name="Model">
///  The workflow to save.</param>
/// <param name="User">
///  The user performing the save.</param>
public record SaveWorkflow(Models.Workflow Model, Models.Laborer User) : IRequest<bool>;

/// <summary>
///  Requests enabling or disabling a workflow.
/// </summary>
/// <param name="Id">
///  The workflow identifier.</param>
/// <param name="Enabled">
///  The desired state.</param>
/// <param name="User">
///  The user performing the change.</param>
public record SetWorkflowEnabled(int Id, bool Enabled, Models.Laborer User) : IRequest<bool>;

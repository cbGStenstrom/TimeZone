using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Text;
using System.Threading.Tasks;
using MediatR;
using Microsoft.EntityFrameworkCore;
using TimeKeeper.DataAccess.Entities;
using TimeKeeper.Domain.Utilities.Mappers;

namespace TimeKeeper.Domain.Commands
{
    public class WorkItemCommandHandler(TimeKeeperDbContext ctx) :
                IRequestHandler<AddWorkItem, Models.WorkItem>,
                IRequestHandler<DeleteWorkItem, Models.WorkItem?>,
                IRequestHandler<UpdateWorkItem, Boolean>,
                IRequestHandler<ToggleWorkItemStatus, Boolean>,
                IRequestHandler<SetWorkItemReviewState, Boolean>,
                IRequestHandler<GetWorkItemRoleSteps, List<Models.WorkflowStep>>
    {
        #region properties/fields

        TimeKeeperDbContext _dbCtx = ctx;

        #endregion properties/fields

        #region Handlers

        /// <summary>
        /// Adds a new WorkItem and any navigation properties that may be associated with it.
        /// </summary>
        /// <param name="request"></param>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        public async Task<Models.WorkItem> Handle(AddWorkItem request, CancellationToken cancellationToken)
        {
            await ValidateType(request.Model.WorkItemType, null, cancellationToken);
            var steps = await WorkflowStepSupport.LoadSteps(this._dbCtx, await GetWorkflowId(request.Model.WorkItemType, cancellationToken), cancellationToken);
            WorkItem entity = request.Model.MapDomainToEntity();
            entity.WorkflowStepId = Models.WorkflowRules.ResolveStep(steps, request.Model.WorkflowStepId);
            entity.IsInReview = Models.WorkflowRules.ResolveIsInReview(steps?.FirstOrDefault(s => s.Id == entity.WorkflowStepId), entity.IsInReview);
            entity.CreatedDate = entity.UpdatedDate = DateTime.UtcNow;

            await using var transaction = await this._dbCtx.Database.BeginTransactionAsync(cancellationToken);
            this._dbCtx.WorkItems.Add(entity);
            await this._dbCtx.SaveChangesAsync(cancellationToken);

            if (entity.WorkflowStepId != null)
            {
                WorkflowStepSupport.AddHistory(this._dbCtx, entity.Id, null, entity.WorkflowStepId, entity.UpdatedBy);
                await this._dbCtx.SaveChangesAsync(cancellationToken);
            }

            await transaction.CommitAsync(cancellationToken);

            await _dbCtx.Entry(entity).Reference(w => w.Type).LoadAsync(cancellationToken);
            await _dbCtx.Entry(entity).Reference(w => w.WorkflowStep).LoadAsync(cancellationToken);
            Models.WorkItem result = entity.MapEntityToDomain();
            result.TakeSnapshot();
            return result;
        }

        /// <summary>
        /// Permanently Deletes the existing WorkItem which is associated with the <paramref name="WorkItemID"/> 
        /// </summary>
        /// <param name="request"></param>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        public async Task<Models.WorkItem?> Handle(DeleteWorkItem request, CancellationToken cancellationToken)
        {
            WorkItem? entity = await this._dbCtx.WorkItems.FirstOrDefaultAsync(e => e.Id == request.WorkItemID);

            if (entity == null) { return null; }

            this._dbCtx.WorkItems.Remove(entity);
            await this._dbCtx.SaveChangesAsync(cancellationToken);

            Models.WorkItem result = entity.MapEntityToDomain();
            return result;
        }

        /// <summary>
        ///  Toggles the Open/Closed status of the WorkItemID 
        /// </summary>
        /// <param name="request"></param>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        /// <exception cref="NotImplementedException"></exception>
        public async Task<bool> Handle(ToggleWorkItemStatus request, CancellationToken cancellationToken)
        {
            WorkItem? existingEntity = await this._dbCtx.WorkItems.FirstOrDefaultAsync(e => e.Id == request.WorkItemID, cancellationToken);

            if (existingEntity == null) return false;

            existingEntity.IsOpen = request.IsOpen;
            return (await this._dbCtx.SaveChangesAsync(cancellationToken)) > 0;
        }

        /// <summary>
        /// Updates the <paramref name="Model"/> argument and any navigation properties that may be 
        /// populated.
        /// </summary>
        /// <param name="request"></param>
        /// <param name="cancellationToken"></param>
        /// <returns></returns>
        public async Task<Boolean> Handle(UpdateWorkItem request, CancellationToken cancellationToken)
        {
            bool result = false;

            WorkItem? existingEntity = await this._dbCtx.WorkItems.Include(e => e.TimeEntries).FirstOrDefaultAsync(e => e.Id == request.Model.Id, cancellationToken);

            if (existingEntity != null)
            {
                await ValidateType(request.Model.WorkItemType, existingEntity.WorkItemType, cancellationToken);
                var previousStepId = existingEntity.WorkflowStepId;
                var typeChanged = request.Model.WorkItemType != existingEntity.WorkItemType;
                var steps = await WorkflowStepSupport.LoadSteps(this._dbCtx, await GetWorkflowId(request.Model.WorkItemType, cancellationToken), cancellationToken);
                var resolvedStepId = ResolveUpdatedStep(steps, request.Model, previousStepId, typeChanged);

                request.Model.MapDomainToEntity(ref existingEntity);
                existingEntity.WorkflowStepId = resolvedStepId;
                existingEntity.IsInReview = Models.WorkflowRules.ResolveIsInReview(steps?.FirstOrDefault(s => s.Id == resolvedStepId), existingEntity.IsInReview);
                request.Model.IsInReview = existingEntity.IsInReview;
                WorkflowStepSupport.AddHistory(this._dbCtx, existingEntity.Id, previousStepId, resolvedStepId, request.Model.UpdatedBy);

                await this._dbCtx.SaveChangesAsync(cancellationToken);
                var type = await _dbCtx.Entry(existingEntity).Reference(w => w.Type)
                    .Query().SingleAsync(cancellationToken);
                await _dbCtx.Entry(existingEntity).Reference(w => w.WorkflowStep).LoadAsync(cancellationToken);
                request.Model.WorkflowStepId = resolvedStepId;
                request.Model.WorkflowStep = existingEntity.WorkflowStep?.MapEntityToDomain();
                request.Model.Type = type.MapEntityToDomain();
                request.Model.TakeSnapshot();
                result = true;
            }

            return result;

        }

        /// <summary>
        ///  Gets the steps of the activity's workflow that have a role.
        /// </summary>
        /// <param name="request">
        ///  The activity and role.</param>
        /// <param name="cancellationToken">
        ///  A token to monitor for cancellation.</param>
        /// <returns>
        ///  The matching steps; empty when the activity has no workflow or no such step.</returns>
        public async Task<List<Models.WorkflowStep>> Handle(GetWorkItemRoleSteps request, CancellationToken cancellationToken)
        {
            var typeId = await this._dbCtx.WorkItems.AsNoTracking().Where(e => e.Id == request.WorkItemID)
                .Select(e => e.WorkItemType).FirstOrDefaultAsync(cancellationToken);
            var steps = await WorkflowStepSupport.LoadSteps(this._dbCtx, await GetWorkflowId(typeId, cancellationToken), cancellationToken);
            return Models.WorkflowRules.FindStepsByRole(steps, request.Role).ToList();
        }

        /// <summary>
        ///  Puts an activity into or out of review, moving its workflow step to match.
        /// </summary>
        /// <remarks>
        ///  Entering review moves to the workflow's InReview role step; leaving review moves to its
        ///  InProgress role step. When the workflow has no such step only <c>IsInReview</c> changes.
        ///  When several steps have the role a destination must be supplied. A step change is
        ///  recorded in the step history.</remarks>
        /// <param name="request">
        ///  The activity, target state, optional destination and user.</param>
        /// <param name="cancellationToken">
        ///  A token to monitor for cancellation.</param>
        /// <returns>
        ///  <see langword="true"/> when the activity exists and was saved.</returns>
        /// <exception cref="InvalidOperationException">
        ///  Thrown when several steps have the role and no valid destination was supplied.</exception>
        public async Task<bool> Handle(SetWorkItemReviewState request, CancellationToken cancellationToken)
        {
            WorkItem? entity = await this._dbCtx.WorkItems.FirstOrDefaultAsync(e => e.Id == request.WorkItemID, cancellationToken);
            if (entity == null) return false;

            var steps = await WorkflowStepSupport.LoadSteps(this._dbCtx, await GetWorkflowId(entity.WorkItemType, cancellationToken), cancellationToken);
            var candidates = Models.WorkflowRules.FindStepsByRole(steps,
                request.InReview ? Enums.WorkflowStepRole.InReview : Enums.WorkflowStepRole.InProgress);

            Models.WorkflowStep? target = null;
            if (request.DestinationStepId.HasValue)
            {
                target = candidates.FirstOrDefault(s => s.Id == request.DestinationStepId.Value)
                    ?? throw new InvalidOperationException("The selected step is not a valid destination for this Activity.");
            }
            else if (candidates.Count > 1)
            {
                throw new InvalidOperationException("Select the step to move the Activity to.");
            }
            else target = candidates.FirstOrDefault();

            var previousStepId = entity.WorkflowStepId;
            if (target != null) entity.WorkflowStepId = target.Id;
            entity.IsInReview = request.InReview;
            entity.UpdatedDate = DateTime.UtcNow;
            entity.UpdatedBy = string.IsNullOrWhiteSpace(request.Username) ? entity.UpdatedBy : request.Username;
            WorkflowStepSupport.AddHistory(this._dbCtx, entity.Id, previousStepId, entity.WorkflowStepId, request.Username);

            await this._dbCtx.SaveChangesAsync(cancellationToken);
            return true;
        }
        /// <summary>
        ///  Gets the workflow assigned to an Activity Type.
        /// </summary>
        /// <param name="typeId">
        ///  The Activity Type identifier.</param>
        /// <param name="ct">
        ///  A token to monitor for cancellation.</param>
        /// <returns>
        ///  The workflow identifier, or <see langword="null"/> when the type has none.</returns>
        async Task<int?> GetWorkflowId(int? typeId, CancellationToken ct) =>
            await _dbCtx.WorkItemTypes.AsNoTracking().Where(t => t.Id == typeId).Select(t => t.WorkflowId).SingleAsync(ct);

        /// <summary>
        ///  Decides the step an updated activity must have.
        /// </summary>
        /// <remarks>
        ///  When the type changed, a supplied step is kept only if it belongs to the new workflow;
        ///  otherwise the activity is mapped like an existing activity (closed: last step, in
        ///  review: review step, else first) or cleared when the new type has no workflow. When the
        ///  type did not change, a missing step keeps the current step if it is still valid and
        ///  otherwise defaults to the first step; a supplied step must belong to the workflow.</remarks>
        /// <param name="steps">
        ///  The ordered steps of the type's workflow, or <see langword="null"/>.</param>
        /// <param name="model">
        ///  The submitted activity.</param>
        /// <param name="currentStepId">
        ///  The stored step before the update.</param>
        /// <param name="typeChanged">
        ///  Whether the Activity Type changed.</param>
        /// <returns>
        ///  The step identifier to store.</returns>
        static int? ResolveUpdatedStep(List<Models.WorkflowStep>? steps, Models.WorkItem model, int? currentStepId, bool typeChanged)
        {
            if (steps == null)
            {
                return typeChanged ? null : Models.WorkflowRules.ResolveStep(null, model.WorkflowStepId);
            }

            if (typeChanged)
            {
                var keep = model.WorkflowStepId != null && steps.Any(s => s.Id == model.WorkflowStepId);
                return keep ? model.WorkflowStepId : Models.WorkflowRules.MapLegacyStatus(steps, model.IsOpen, model.IsInReview)?.Id;
            }

            var supplied = model.WorkflowStepId ?? (steps.Any(s => s.Id == currentStepId) ? currentStepId : null);
            return Models.WorkflowRules.ResolveStep(steps, supplied);
        }

        async Task ValidateType(int? id, int? previous, CancellationToken ct)
        {
            if (id == null) throw new InvalidOperationException("Work Item Type is required.");
            var type = await _dbCtx.WorkItemTypes.AsNoTracking().SingleOrDefaultAsync(t => t.Id == id, ct);
            Models.WorkItemTypeRules.ValidateAssignment(id, previous, type?.Id, type?.IsEnabled ?? false);
        }
        #endregion Handlers

    }

    /// <summary>
    /// Adds a new WorkItem and any navigation properties that may be associated with it.
    /// </summary>
    /// <param name="Model"></param>
    public record AddWorkItem(Models.WorkItem Model) : IRequest<Models.WorkItem>;

    /// <summary>
    /// Permanently Deletes the existing WorkItem which is associated with the <paramref name="WorkItemID"/> 
    /// argument.
    /// </summary>
    /// <param name="WorkItemID"></param>
    public record DeleteWorkItem(int WorkItemID) : IRequest<Models.WorkItem?>;

    /// <summary>
    /// Updates the IsOpen flag associated with the <paramref name="WorkItemID"/> argument.
    /// </summary>
    /// <param name="WorkItemID"></param>
    /// <param name="IsOpen"></param>
    public record ToggleWorkItemStatus(int WorkItemID, bool IsOpen) : IRequest<bool>;

    /// <summary>
    /// Updates the <paramref name="Model"/> argument and any navigation properties that may be 
    /// populated.
    /// </summary>
    /// <param name="Model"></param>
    public record UpdateWorkItem(Models.WorkItem Model) : IRequest<Boolean>;

    /// <summary>
    /// Puts an activity into or out of review, moving its workflow step by role.
    /// </summary>
    /// <param name="WorkItemID"></param>
    /// <param name="InReview"></param>
    /// <param name="Username"></param>
    /// <param name="DestinationStepId">The chosen step when several steps have the target role.</param>
    public record SetWorkItemReviewState(int WorkItemID, bool InReview, string Username, int? DestinationStepId = null) : IRequest<Boolean>;

    /// <summary>
    /// Gets the steps of an activity's workflow that have a role.
    /// </summary>
    /// <param name="WorkItemID"></param>
    /// <param name="Role"></param>
    public record GetWorkItemRoleSteps(int WorkItemID, Enums.WorkflowStepRole Role) : IRequest<List<Models.WorkflowStep>>;

}

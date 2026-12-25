using MediatR;
using Microsoft.EntityFrameworkCore;
using System.Collections.Specialized;
using TimeKeeper.DataAccess.Entities;
using TimeKeeper.Domain.Queries;
using TimeKeeper.Domain.Services;
using TimeKeeper.Domain.Utilities;
using TimeKeeper.Domain.Utilities.Mappers;

namespace TimeKeeper.Domain.Commands
{
    public class TimeEntryCommandHandler(TimeKeeperDbContext ctx, TimeEntryServiceOptions options) :
            IRequestHandler<CreateTimeEntry, Models.TimeEntry?>,
            IRequestHandler<EndWorkOnWorkItem, Models.TimeEntry?>,
            IRequestHandler<StartWorkOnWorkItem, Models.TimeEntry>,
            IRequestHandler<SwitchActiveWork, Models.TimeEntry>,
            IRequestHandler<UpdateTimeEntry, Models.TimeEntry>,
            IRequestHandler<DeleteTimeEntry, bool>
    {
        #region properties

        TimeKeeperDbContext _dbCtx = ctx;

        IMediator? _mediator = options.Mediator;

        #endregion properties

        #region data
        #endregion data

        #region ctor
        #endregion ctor

        #region public

        public async Task<Models.TimeEntry?> Handle(CreateTimeEntry request, CancellationToken cancellationToken)
        {
            Models.TimeEntry? result = null;
            TimeEntry? entity = request.Model.MapDomainToEntity();

            entity.CreatedBy    = entity.UpdatedBy   = request.User.Username;
            entity.CreatedDate  = entity.UpdatedDate = DateTime.UtcNow;
            entity.LaborerId    = request.User.Id;

            var stepId = await WorkflowStepSupport.ResolveRequestedStep(this._dbCtx, entity.WorkItemId, request.Model.WorkflowStepId, cancellationToken);

            await using var transaction = await this._dbCtx.Database.BeginTransactionAsync(cancellationToken);
            await this._dbCtx.TimeEntries.AddAsync(entity, cancellationToken);
            await this._dbCtx.SaveChangesAsync(cancellationToken);
            await this.ApplyStep(entity, stepId, request.User.Username, cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            result = entity.MapEntityToDomain();
            result.WorkflowStepId = stepId;

            return result;
        }

        /// <summary>
        ///  Moves the activity of a saved time entry to the requested step and records the history,
        ///  inside the caller's transaction.
        /// </summary>
        /// <param name="entity">
        ///  The saved time entry.</param>
        /// <param name="stepId">
        ///  The validated step, or <see langword="null"/> for no change.</param>
        /// <param name="username">
        ///  The user responsible.</param>
        /// <param name="cToken">
        ///  A token to monitor for cancellation.</param>
        async Task ApplyStep(TimeEntry entity, int? stepId, string username, CancellationToken cToken)
        {
            if (stepId == null) return;

            await WorkflowStepSupport.ApplyTimeEntryStep(this._dbCtx, entity.WorkItemId, stepId.Value, entity.Id, username, cToken);
            await this._dbCtx.SaveChangesAsync(cToken);
        }

        public async Task<bool> Handle(DeleteTimeEntry request, CancellationToken cancellationToken)
        {
            bool result = false;

            DataAccess.Entities.TimeEntry? entity = await this._dbCtx.TimeEntries.FirstOrDefaultAsync(e => e.Id == request.Model.Id);

            if (entity != null)
            {
                this._dbCtx.TimeEntries.Remove(entity);
                result = this._dbCtx.SaveChanges() > 0;
            }

            return result;
        }

        /// <summary>
        ///  Completes the persisted entry and its associated review status in one save boundary.
        /// </summary>
        /// <param name="request">The completion options and accomplishment HTML.</param>
        /// <param name="cancellationToken">Cancellation for database operations.</param>
        /// <returns>The completed entry, or null when its identity was not found.</returns>
        public async Task<Models.TimeEntry?> Handle(EndWorkOnWorkItem request, CancellationToken cancellationToken)
        {
            Models.TimeEntry? result = null;

            DataAccess.Entities.TimeEntry? entity = await this._dbCtx.TimeEntries.FirstOrDefaultAsync(e => e.Id == request.Model.Id, cancellationToken);

            if(entity != null)
            {
                var stepId = await WorkflowStepSupport.ResolveRequestedStep(this._dbCtx, entity.WorkItemId, request.Model.WorkflowStepId, cancellationToken);

                await using var transaction = await this._dbCtx.Database.BeginTransactionAsync(cancellationToken);
                entity.EndWork          = DateTime.UtcNow;
                entity.UpdatedDate      = DateTime.UtcNow;
                entity.UpdatedBy        = request.Username;
                entity.Accomplishment   = request.Model.Accomplishment;

                WorkItem? workItem = await this._dbCtx.WorkItems.FirstOrDefaultAsync(e => e.Id == entity.WorkItemId, cancellationToken);

                if (workItem != null)
                {
                    if (!request.PreserveWorkItemStatus)
                    {
                        workItem.IsOpen = !request.CloseWorkItem;
                        workItem.IsInReview = request.SubmittedForReview;
                    }
                    else if (request.SubmittedForReview)
                    {
                        workItem.IsInReview = true;
                    }
                }

                await this._dbCtx.SaveChangesAsync();
                await this.ApplyStep(entity, stepId, request.Username, cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                result = entity.MapEntityToDomain();
                result.WorkflowStepId = stepId;
            }

            return result;
        }

        /// <summary>
        ///  Starts work with the existing active-entry guard and current UTC audit timestamps.
        /// </summary>
        /// <param name="request">The selected work and session laborer.</param>
        /// <param name="cancellationToken">Cancellation for persistence.</param>
        /// <returns>The persisted active entry.</returns>
        public async Task<Models.TimeEntry> Handle(StartWorkOnWorkItem request, CancellationToken cancellationToken)
        {
            // We have to make sure that there is not already an active TimeENtry
            //
            Models.TimeEntry? activeTimeEntry = (this._mediator != null) ?
                await this._mediator.Send(new GetActiveTimeEntry()) : null;

            if (activeTimeEntry != null)
            {
                var msg = $"There is already an active TimeEntry for {activeTimeEntry.WorkItem?.Title}. Close this entry before beginning another.";
                throw new SystemException(msg);
            }

            // If there is not already an active TimeEntry then begin the new one.
            //
            Models.TimeEntry? result = null;
            TimeEntry? entity = request.Model.MapDomainToEntity();

            entity.CreatedBy    = entity.UpdatedBy = request.User.Username;
            entity.CreatedDate  = entity.UpdatedDate = DateTime.UtcNow;
            entity.StartWork    = DateTime.UtcNow;
            entity.LaborerId    = request.User.Id;

            var stepId = await WorkflowStepSupport.ResolveRequestedStep(this._dbCtx, entity.WorkItemId, request.Model.WorkflowStepId, cancellationToken);

            await using var transaction = await this._dbCtx.Database.BeginTransactionAsync(cancellationToken);
            await this._dbCtx.TimeEntries.AddAsync(entity);
            await this._dbCtx.SaveChangesAsync();
            await this.ApplyStep(entity, stepId, request.User.Username, cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            result = entity.MapEntityToDomain();
            result.WorkflowStepId = stepId;

            return result;
        }

        /// <summary>
        ///  Stops the running entry and starts the new one in a single transaction. The stop only
        ///  succeeds while the entry is still the one running, so a concurrent change fails the
        ///  whole switch and leaves the running entry untouched.
        /// </summary>
        /// <param name="request">The entry to stop, the entry to start and the session laborer.</param>
        /// <param name="cancellationToken">Cancellation for persistence.</param>
        /// <returns>The persisted new entry.</returns>
        /// <exception cref="SystemException">
        ///  The entry to stop is no longer running, or another entry is running.</exception>
        public async Task<Models.TimeEntry> Handle(SwitchActiveWork request, CancellationToken cancellationToken)
        {
            TimeEntry entity = request.Start.MapDomainToEntity();

            entity.CreatedBy   = entity.UpdatedBy   = request.User.Username;
            entity.CreatedDate = entity.UpdatedDate = DateTime.UtcNow;
            entity.LaborerId   = request.User.Id;
            entity.EndWork     = null;

            var stepId = await WorkflowStepSupport.ResolveRequestedStep(this._dbCtx, entity.WorkItemId, request.Start.WorkflowStepId, cancellationToken);

            await using var transaction = await this._dbCtx.Database.BeginTransactionAsync(cancellationToken);

            int stopId = request.Stop.Id;
            DateTime now = DateTime.UtcNow;
            string username = request.User.Username;
            int stopped = await this._dbCtx.TimeEntries
                .Where(e => e.Id == stopId && e.EndWork == null)
                .ExecuteUpdateAsync(s => s.SetProperty(e => e.EndWork, now)
                                          .SetProperty(e => e.UpdatedDate, now)
                                          .SetProperty(e => e.UpdatedBy, username), cancellationToken);

            if (stopped == 0) throw new SystemException("The running time entry is no longer active, so the switch was not made.");

            if (await this._dbCtx.TimeEntries.AnyAsync(e => e.EndWork == null && e.Id != stopId, cancellationToken))
            {
                throw new SystemException("Another time entry is already running, so the switch was not made.");
            }

            await this._dbCtx.TimeEntries.AddAsync(entity, cancellationToken);
            await this._dbCtx.SaveChangesAsync(cancellationToken);
            await this.ApplyStep(entity, stepId, request.User.Username, cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            var result = entity.MapEntityToDomain();
            result.WorkflowStepId = stepId;
            return result;
        }

        public async Task<Models.TimeEntry> Handle(UpdateTimeEntry request, CancellationToken cancellationToken)
        {
            Models.TimeEntry result = request.Model;

            DataAccess.Entities.TimeEntry? entity = await this._dbCtx.TimeEntries.FirstOrDefaultAsync(e => e.Id == request.Model.Id);

            if (entity != null)
            {
                var stepId = await WorkflowStepSupport.ResolveRequestedStep(this._dbCtx, request.Model.WorkItemId, request.Model.WorkflowStepId, cancellationToken);

                await using var transaction = await this._dbCtx.Database.BeginTransactionAsync(cancellationToken);
                entity.StartWork = request.Model.StartWork?.ConvertLocalToUtc();
                entity.EndWork = request.Model.EndWork?.ConvertLocalToUtc();
                entity.Accomplishment = request.Model.Accomplishment;
                entity.WorkItemId = request.Model.WorkItemId;
                entity.UpdatedDate = DateTime.UtcNow;
                entity.UpdatedBy = request.User.Username;

                await this._dbCtx.SaveChangesAsync();
                await this.ApplyStep(entity, stepId, request.User.Username, cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                result = entity.MapEntityToDomain();
                result.WorkflowStepId = stepId;
            }

            return result;
        }

        #endregion public
    }

    public record CreateTimeEntry(Models.TimeEntry Model, Models.Laborer User) : IRequest<Models.TimeEntry>;

    public record DeleteTimeEntry(Models.TimeEntry Model, string Username) : IRequest<bool>;

    /// <summary>
    ///  Completes an entry, optionally preserving status except for an explicit review submission.
    /// </summary>
    public record EndWorkOnWorkItem(Models.TimeEntry Model, string Username, bool SubmittedForReview = false, bool CloseWorkItem = false, bool PreserveWorkItemStatus = false) : IRequest<Models.TimeEntry?>;

    public record StartWorkOnWorkItem(Models.TimeEntry Model, Models.Laborer User) : IRequest<Models.TimeEntry>;

    /// <summary>
    ///  Atomically stops the running entry and starts a new one.
    /// </summary>
    public record SwitchActiveWork(Models.TimeEntry Stop, Models.TimeEntry Start, Models.Laborer User) : IRequest<Models.TimeEntry>;

    public record UpdateTimeEntry(Models.TimeEntry Model, Models.Laborer User) : IRequest<Models.TimeEntry>;
}

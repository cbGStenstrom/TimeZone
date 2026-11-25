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

            await this._dbCtx.TimeEntries.AddAsync(entity, cancellationToken);
            await this._dbCtx.SaveChangesAsync(cancellationToken);

            result = entity.MapEntityToDomain();

            return result;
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

                try
                {
                    await this._dbCtx.SaveChangesAsync(cancellationToken);
                }
                catch
                {
                    // WHAT: Discard failed tracked values before another operation can save them.
                    // WHY: A failed PR must not leak completion or review changes into a later save.
                    this._dbCtx.ChangeTracker.Clear();
                    throw;
                }
                result = entity.MapEntityToDomain();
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

            try
            {
                await this._dbCtx.TimeEntries.AddAsync(entity, cancellationToken);
                await this._dbCtx.SaveChangesAsync(cancellationToken);
            }
            catch
            {
                // WHAT: Discard the failed insert so an explicit retry cannot save two entries.
                this._dbCtx.ChangeTracker.Clear();
                throw;
            }


            result = entity.MapEntityToDomain();

            return result;
        }

        public async Task<Models.TimeEntry> Handle(UpdateTimeEntry request, CancellationToken cancellationToken)
        {
            Models.TimeEntry result = request.Model;

            DataAccess.Entities.TimeEntry? entity = await this._dbCtx.TimeEntries.FirstOrDefaultAsync(e => e.Id == request.Model.Id);

            if (entity != null)
            {
                entity.StartWork = request.Model.StartWork?.ConvertLocalToUtc();
                entity.EndWork = request.Model.EndWork?.ConvertLocalToUtc();
                entity.Accomplishment = request.Model.Accomplishment;
                entity.WorkItemId = request.Model.WorkItemId;
                entity.UpdatedDate = DateTime.UtcNow;
                entity.UpdatedBy = request.User.Username;

                await this._dbCtx.SaveChangesAsync();
                result = entity.MapEntityToDomain();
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

    public record UpdateTimeEntry(Models.TimeEntry Model, Models.Laborer User) : IRequest<Models.TimeEntry>;
}

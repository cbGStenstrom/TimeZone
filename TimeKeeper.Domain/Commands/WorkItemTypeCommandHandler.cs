using MediatR;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using TimeKeeper.DataAccess.Entities;
namespace TimeKeeper.Domain.Commands;

#region handler

/// <summary>
///  Handles commands that create, update, enable or disable, and delete work item types using the 
///  data context.
/// </summary>
/// <remarks>
///  Enforces unique work item type names, updates audit fields on changes, and prevents deletion 
///  when related work items exist.</remarks>
/// <param name="ctx">
///  Database context used to query and persist work item type data.</param>
public class WorkItemTypeCommandHandler(TimeKeeperDbContext ctx) :
    IRequestHandler<SaveWorkItemType, bool>, 
    IRequestHandler<SetWorkItemTypeEnabled, bool>, 
    IRequestHandler<DeleteWorkItemType, bool> 
{

    #region public methods

    /// <summary>
    ///  Deletes the specified work item type when it exists and is not referenced by any work items.
    /// </summary>
    /// <param name="request">
    ///  The delete request containing the identifier of the work item type.</param>
    /// <param name="cToken">
    ///  A token to monitor for cancellation of the operation.</param>
    /// <returns>
    ///  <see langword="true"/> when the work item type is deleted; <see langword="false"/> when no 
    ///  matching work item type is found.</returns>
    /// <exception cref="InvalidOperationException">
    ///  Thrown when one or more work items reference the work item type.</exception>
    public async Task<bool> Handle(DeleteWorkItemType request, CancellationToken cToken)
    {
        var entity = await ctx.WorkItemTypes.SingleOrDefaultAsync(t => t.Id == request.Id, cToken);
        
        if (entity == null) return false;

        if (await ctx.WorkItems.AnyAsync(w => w.WorkItemType == request.Id, cToken))
        {
            throw new InvalidOperationException("Activities now reference this type. Refresh and confirm disabling it instead.");
        }

        ctx.WorkItemTypes.Remove(entity); 
        await Save(cToken); 
        return true;
    }

    /// <summary>
    ///  Creates a new work item type or updates an existing one, then persists the changes.
    /// </summary>
    /// <param name="request">
    ///  The save request containing the work item type model and user information.</param>
    /// <param name="cToken">
    ///  A token used to cancel the asynchronous operation.</param>
    /// <returns>
    ///  <see langword="true"/> when changes are saved; <see langword="false"/> when no values changed 
    ///  for an existing work item type.</returns>
    /// <exception cref="InvalidOperationException">
    ///  Thrown when another work item type already uses the same name, or when the target work item 
    ///  type no longer exists.</exception>
    public async Task<bool> Handle(SaveWorkItemType request, CancellationToken cToken)
    {
        var m = request.Model; m.Validate();
        if (await ctx.WorkItemTypes.AnyAsync(t => (m.IsNew || t.Id != m.Id) && t.Name == m.Name, cToken))
        {
            throw new InvalidOperationException("An Activity Type with this name already exists.");
        }

        // WHAT: Create a new entity if the model is new; otherwise, retrieve the existing entity
        //  by its identifier. If the entity does not exist, throw an exception indicating that the
        //  activity type no longer exists and suggest refreshing the list.
        var entity = m.IsNew ? new WorkItemType() : 
                               await ctx.WorkItemTypes.SingleOrDefaultAsync(t => t.Id == m.Id, cToken) ?? 
                               throw new InvalidOperationException("Activity Type no longer exists. Refresh the list.");

        // WHAT: If the model is not new and all properties match the existing entity, return false to
        //  indicate that no changes were made.
        if (!m.IsNew && entity.Name == m.Name && entity.Description == m.Description && entity.Icon == m.Icon && entity.IsEnabled == m.IsEnabled && entity.WorkflowId == m.WorkflowId && entity.CategoryId == m.CategoryId)
        {
            return false;
        }

        // WHAT: A workflow can only be newly assigned when it exists and is enabled.
        var workflowChanged = !m.IsNew && entity.WorkflowId != m.WorkflowId;
        if (m.WorkflowId != null && (m.IsNew || workflowChanged))
        {
            var workflow = await ctx.Workflows.AsNoTracking().SingleOrDefaultAsync(w => w.Id == m.WorkflowId, cToken);
            if (workflow == null || !workflow.IsEnabled)
            {
                throw new InvalidOperationException("Select an enabled Workflow. The selected workflow may have changed; reopen the form to refresh choices.");
            }
        }

        var newWorkflowSteps = workflowChanged
            ? await WorkflowStepSupport.LoadSteps(ctx, m.WorkflowId, cToken)
            : null;
        if (workflowChanged && request.InReviewStepId is int selectedStepId &&
            newWorkflowSteps?.Any(s => s.Id == selectedStepId && s.Role == TimeKeeper.Domain.Enums.WorkflowStepRole.InReview) != true)
        {
            throw new InvalidOperationException("The selected In Review step no longer belongs to the new workflow.");
        }

        if (workflowChanged && newWorkflowSteps != null &&
            await ctx.WorkItems.AnyAsync(w => w.WorkItemType == entity.Id && w.IsOpen && w.IsInReview, cToken))
        {
            _ = Models.WorkflowRules.MapLegacyStatus(newWorkflowSteps, true, true, request.InReviewStepId);
        }

        // WHAT: A category can only be assigned when it still exists.
        if (m.CategoryId != null && (m.IsNew || entity.CategoryId != m.CategoryId) && !await ctx.ActivityCategories.AnyAsync(c => c.Id == m.CategoryId, cToken))
        {
            throw new InvalidOperationException("Select an existing Category. The selected category may have been deleted; refresh the list.");
        }

        // WHAT: If the model is new, set the created date and created by properties, and add the entity
        //  to the context. Then, update the entity's properties with the values from the model, set
        //  the updated date and updated by properties, save the changes, and update the model's Id and
        //  IsNew properties. Finally, return true to indicate that changes were made.
        if (m.IsNew) 
        { 
            entity.CreatedDate = DateTime.UtcNow; 
            entity.CreatedBy = request.User.Username; 
            ctx.WorkItemTypes.Add(entity); 
        }

        // WHAT: Update the entity's properties with the values from the model, set the updated date
        //  and updated by properties.
        entity.Name = m.Name; 
        entity.Description = m.Description; 
        entity.Icon = m.Icon; 
        entity.IsEnabled = m.IsEnabled;
        entity.WorkflowId = m.WorkflowId;
        entity.CategoryId = m.CategoryId;
        entity.UpdatedDate = DateTime.UtcNow; 
        entity.UpdatedBy = request.User.Username;

        // WHAT: Save the type and, when its workflow changed, remap its activities in the same
        //  transaction. Update the model's Id and IsNew properties afterwards.
        await using var transaction = await ctx.Database.BeginTransactionAsync(cToken);
        try
        {
            await Save(cToken);

            if (workflowChanged)
            {
                await this.RemapActivities(entity.Id, m.WorkflowId, request.InReviewStepId, request.User.Username, cToken);
            }

            await transaction.CommitAsync(cToken);
        }
        catch
        {
            ctx.ChangeTracker.Clear();
            throw;
        }

        m.Id = entity.Id; 
        m.IsNew = false;

        // WHAT: Return true to indicate that changes were made and the save operation was successful.
        return true;
    }

    /// <summary>
    ///  Updates the enabled state of a work item type and persists the change.
    /// </summary>
    /// <remarks>
    ///  When a change is applied, updates audit fields for last update time and user before
    ///  saving.</remarks>
    /// <param name="request">
    ///  Request containing the work item type identifier, target enabled state, and user information.
    /// </param>
    /// <param name="cToken">
    ///  Token used to cancel the asynchronous operation.</param>
    /// <returns>
    ///  <see langword="true"/> when the enabled state is changed and saved; otherwise, <see langword="false"/> 
    ///  when the requested state matches the current state.</returns>
    /// <exception cref="InvalidOperationException">
    ///  Thrown when the work item type no longer exists.</exception>
    public async Task<bool> Handle(SetWorkItemTypeEnabled request, CancellationToken cToken)
    {
        // WHAT: Retrieve the work item type entity by its identifier. If it does not exist, throw
        //  an exception indicating that the activity type no longer exists and suggest refreshing
        //  the list.
        var entity = await ctx.WorkItemTypes.SingleOrDefaultAsync(t => t.Id == request.Id, cToken) ?? 
                            throw new InvalidOperationException("Activity Type no longer exists. Refresh the list.");

        // WHAT: If the current enabled state matches the requested state, return false to indicate
        //  that no changes were made. 
        if (entity.IsEnabled == request.Enabled) return false;

        // WHAT: Update the entity's enabled state and audit fields for last update time and user.
        entity.IsEnabled = request.Enabled; 
        entity.UpdatedDate = DateTime.UtcNow; 
        entity.UpdatedBy = request.User.Username;

        // WHAT: Save the changes to the database and return true to indicate that the enabled state
        // was changed and the save operation was successful.
        await Save(cToken); 
        return true;
    }

    #endregion public methods

    #region helper methods

    /// <summary>
    ///  Places every activity of a type into the step of its new workflow, or clears the step.
    /// </summary>
    /// <remarks>
    ///  Uses <see cref="Models.WorkflowRules.MapLegacyStatus"/> for each activity and writes a
    ///  history row for every activity whose step changes.</remarks>
    /// <param name="typeId">
    ///  The Activity Type identifier.</param>
    /// <param name="workflowId">
    ///  The new workflow, or <see langword="null"/> to clear steps.</param>
    /// <param name="inReviewStepId">
    ///  The user-selected In Review step for all review activities when the workflow has multiple
    ///  In Review role steps.</param>
    /// <param name="user">
    ///  The user name for history rows.</param>
    /// <param name="ct">
    ///  A token to monitor for cancellation.</param>
    async Task RemapActivities(int typeId, int? workflowId, int? inReviewStepId, string user, CancellationToken ct)
    {
        var steps = await WorkflowStepSupport.LoadSteps(ctx, workflowId, ct);
        var activities = await ctx.WorkItems.Where(w => w.WorkItemType == typeId).ToListAsync(ct);

        foreach (var activity in activities)
        {
            var previous = activity.WorkflowStepId;
            var target = steps == null
                ? null
                : Models.WorkflowRules.MapLegacyStatus(steps, activity.IsOpen, activity.IsInReview, inReviewStepId)?.Id;
            activity.WorkflowStepId = target;
            WorkflowStepSupport.AddHistory(ctx, activity.Id, previous, target, user);
        }

        await Save(ct);
    }

    /// <summary>
    ///  Persists pending changes to the data store asynchronously.
    /// </summary>
    /// <remarks>
    ///  Clears the change tracker when the save fails or is canceled so failed state is not reused 
    ///  by later operations.</remarks>
    /// <param name="ct">
    ///  A token used to propagate notification that the operation should be canceled.</param>
    /// <returns>
    ///  A task that represents the asynchronous save operation.</returns>
    /// <exception cref="InvalidOperationException">
    ///  Thrown when a database constraint violation occurs, such as a duplicate activity type name 
    ///  or a reference that prevents the type from being updated as requested.</exception>
    async Task Save(CancellationToken ct)
    {
        try 
        { 
            await ctx.SaveChangesAsync(ct); 
        }

        // WHAT: Catch database update exceptions that are caused by SQL constraint violations, such as
        //  duplicate names or foreign key references. Clear the change tracker to prevent failed state
        //  from being reused by later operations, and throw an InvalidOperationException with a
        //  user-friendly message indicating the specific constraint violation.
        catch (DbUpdateException ex) when (ex.InnerException is SqlException sql && (sql.Number == 2601 || sql.Number == 2627 || sql.Number == 547))
        {
            ctx.ChangeTracker.Clear();
            throw new InvalidOperationException(sql.Number == 547 ? "Activities reference this type. Refresh and confirm disabling it instead." : "An Activity Type with this name already exists.", ex);
        }
        catch
        {
            // WHAT: Clear the change tracker to prevent failed state from being reused by later
            //  operations, and rethrow the exception to propagate it to the caller.
            ctx.ChangeTracker.Clear();
            throw;
        }
    }

    #endregion helper methods
}

#endregion handler

/// <summary>
///  Represents a request to delete a work item by its identifier.
/// </summary>
/// <param name="Id">
///  The identifier of the work item to delete.</param>
public record DeleteWorkItemType(int Id) : IRequest<bool>;

/// <summary>
///  Represents a request to save a work item type for a specific user.
/// </summary>
/// <remarks>
///  Handled as a MediatR request that returns <see langword="true"/> when the save operation succeeds;
///  otherwise <see langword="false"/>.</remarks>
/// <param name="Model">
///  Work item type data to save.</param>
/// <param name="User">
///  User performing the save operation.</param>
/// <param name="InReviewStepId">
///  The step selected for existing In Review activities when the new workflow has multiple
///  In Review role steps.</param>
public record SaveWorkItemType(Models.WorkItemType Model, Models.Laborer User, int? InReviewStepId = null) : IRequest<bool>;

/// <summary>
///  Represents a request to set whether a work item type is enabled for a specified user.
/// </summary>
/// <remarks>
///  Implements <c>IRequest&lt;bool&gt;</c>.</remarks>
/// <param name="Id">
///  The identifier of the work item type.</param>
/// <param name="Enabled">
///  A value indicating whether the work item type is enabled.</param>
/// <param name="User">
///  The user associated with the change.</param>
public record SetWorkItemTypeEnabled(int Id, bool Enabled, Models.Laborer User) : IRequest<bool>;

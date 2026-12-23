using MediatR;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using TimeKeeper.DataAccess.Entities;
namespace TimeKeeper.Domain.Commands;

#region handler

/// <summary>
///  Handles commands that create, rename and delete Activity Categories.
/// </summary>
/// <param name="ctx">
///  Database context used to query and persist category data.</param>
public class ActivityCategoryCommandHandler(TimeKeeperDbContext ctx) :
    IRequestHandler<SaveActivityCategory, bool>,
    IRequestHandler<DeleteActivityCategory, bool>
{
    #region public methods

    /// <summary>
    ///  Deletes a category that no Activity Type uses.
    /// </summary>
    /// <param name="request">
    ///  The delete request.</param>
    /// <param name="cToken">
    ///  A token to monitor for cancellation.</param>
    /// <returns>
    ///  <see langword="true"/> when deleted; <see langword="false"/> when it no longer exists.
    /// </returns>
    /// <exception cref="InvalidOperationException">
    ///  Thrown when the category is assigned to an Activity Type.</exception>
    public async Task<bool> Handle(DeleteActivityCategory request, CancellationToken cToken)
    {
        var entity = await ctx.ActivityCategories.SingleOrDefaultAsync(c => c.Id == request.Id, cToken);
        if (entity == null) return false;

        if (await ctx.WorkItemTypes.AnyAsync(t => t.CategoryId == request.Id, cToken))
        {
            throw new InvalidOperationException(Models.ActivityCategory.InUseMessage);
        }

        ctx.ActivityCategories.Remove(entity);
        await this.Save(cToken);
        return true;
    }

    /// <summary>
    ///  Creates or renames a category.
    /// </summary>
    /// <param name="request">
    ///  The save request.</param>
    /// <param name="cToken">
    ///  A token to monitor for cancellation.</param>
    /// <returns>
    ///  <see langword="true"/> when saved; <see langword="false"/> when nothing changed.</returns>
    /// <exception cref="InvalidOperationException">
    ///  Thrown when the name is invalid or duplicated, or the category no longer exists.</exception>
    public async Task<bool> Handle(SaveActivityCategory request, CancellationToken cToken)
    {
        var m = request.Model;
        m.Validate();

        if (await ctx.ActivityCategories.AnyAsync(c => (m.IsNew || c.Id != m.Id) && c.Name == m.Name, cToken))
        {
            throw new InvalidOperationException(Models.ActivityCategory.NameDuplicateMessage);
        }

        var entity = m.IsNew ? new ActivityCategory() :
                               await ctx.ActivityCategories.SingleOrDefaultAsync(c => c.Id == m.Id, cToken) ??
                               throw new InvalidOperationException("Category no longer exists. Refresh the list.");

        if (!await ctx.ActivityCategoryKinds.AnyAsync(k => k.Id == m.KindId, cToken))
        {
            throw new InvalidOperationException(Models.ActivityCategory.KindRequiredMessage);
        }

        if (!m.IsNew && entity.Name == m.Name && entity.CategoryKindId == m.KindId) return false;

        if (m.IsNew)
        {
            entity.CreatedDate = DateTime.UtcNow;
            entity.CreatedBy = request.User.Username;
            ctx.ActivityCategories.Add(entity);
        }

        entity.Name = m.Name;
        entity.CategoryKindId = m.KindId;
        entity.UpdatedDate = DateTime.UtcNow;
        entity.UpdatedBy = request.User.Username;

        await this.Save(cToken);
        m.Id = entity.Id;
        m.IsNew = false;
        return true;
    }

    #endregion public methods

    #region helper methods

    /// <summary>
    ///  Persists pending changes, translating constraint violations to user-facing errors.
    /// </summary>
    /// <remarks>
    ///  Clears the change tracker on failure so failed state is not reused.</remarks>
    /// <param name="ct">
    ///  A token to monitor for cancellation.</param>
    /// <returns>
    ///  A task that represents the asynchronous save.</returns>
    private async Task Save(CancellationToken ct)
    {
        try
        {
            await ctx.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException sql && (sql.Number == 2601 || sql.Number == 2627 || sql.Number == 547))
        {
            ctx.ChangeTracker.Clear();
            throw new InvalidOperationException(sql.Number == 547 ? Models.ActivityCategory.InUseMessage : Models.ActivityCategory.NameDuplicateMessage, ex);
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
///  Represents a request to delete a category.
/// </summary>
/// <param name="Id">
///  The category identifier.</param>
public record DeleteActivityCategory(int Id) : IRequest<bool>;

/// <summary>
///  Represents a request to save a category for a user.
/// </summary>
/// <param name="Model">
///  The category to save.</param>
/// <param name="User">
///  The user performing the save.</param>
public record SaveActivityCategory(Models.ActivityCategory Model, Models.Laborer User) : IRequest<bool>;

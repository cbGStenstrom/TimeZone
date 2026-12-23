using TimeKeeper.Domain.Enums;

namespace TimeKeeper.Domain.Utilities.Mappers;

/// <summary>
///  Maps workflow entities to domain models.
/// </summary>
public static class WorkflowMapper
{
    #region public

    /// <summary>
    ///  Maps a workflow entity, including its loaded steps ordered by sort order, to a model.
    /// </summary>
    /// <param name="e">
    ///  The entity to map.</param>
    /// <returns>
    ///  The mapped model.</returns>
    public static Models.Workflow MapEntityToDomain(this DataAccess.Entities.Workflow e) => new()
    {
        Id = e.Id,
        IsNew = false,
        Name = e.Name,
        Description = e.Description,
        IsEnabled = e.IsEnabled,
        Steps = e.Steps.OrderBy(s => s.SortOrder).Select(s => s.MapEntityToDomain()).ToList(),
        CreatedDate = e.CreatedDate,
        CreatedBy = e.CreatedBy,
        UpdatedDate = e.UpdatedDate,
        UpdatedBy = e.UpdatedBy
    };

    /// <summary>
    ///  Maps a workflow step entity to a model.
    /// </summary>
    /// <param name="e">
    ///  The entity to map.</param>
    /// <returns>
    ///  The mapped model.</returns>
    public static Models.WorkflowStep MapEntityToDomain(this DataAccess.Entities.WorkflowStep e) => new()
    {
        Id = e.Id,
        Name = e.Name,
        Role = e.WorkflowStepRoleId is int roleId && Enum.IsDefined(typeof(WorkflowStepRole), roleId)
            ? (WorkflowStepRole)roleId
            : null,
        SortOrder = e.SortOrder,
        CreatedDate = e.CreatedDate,
        CreatedBy = e.CreatedBy,
        UpdatedDate = e.UpdatedDate,
        UpdatedBy = e.UpdatedBy
    };

    #endregion public
}

namespace TimeKeeper.Domain.Utilities.Mappers;

public static class ActivityCategoryMapper
{
    /// <summary>
    ///  Maps a category entity to its domain model.
    /// </summary>
    /// <param name="e">
    ///  The entity to map.</param>
    /// <returns>
    ///  The domain model; counts are filled in by the query.</returns>
    public static Models.ActivityCategory MapEntityToDomain(this DataAccess.Entities.ActivityCategory e) => new()
    {
        Id = e.Id,
        IsNew = false,
        Name = e.Name,
        KindId = e.CategoryKindId,
        KindName = e.Kind?.Name,
        CreatedDate = e.CreatedDate,
        CreatedBy = e.CreatedBy,
        UpdatedDate = e.UpdatedDate,
        UpdatedBy = e.UpdatedBy
    };
}

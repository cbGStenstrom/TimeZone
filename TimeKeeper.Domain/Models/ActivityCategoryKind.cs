namespace TimeKeeper.Domain.Models;

/// <summary>
///  A system-defined Kind that can be assigned to an Activity Category.
/// </summary>
public class ActivityCategoryKind
{
    /// <summary>
    ///  Gets or sets the kind identifier.
    /// </summary>
    public int Id { get; set; }

    /// <summary>
    ///  Gets or sets the kind name.
    /// </summary>
    public string Name { get; set; } = "";
}

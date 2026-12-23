namespace TimeKeeper.Domain.Models;

/// <summary>
///  A named group of Activity Types that share common characteristics.
/// </summary>
public class ActivityCategory
{
    #region constants

    /// <summary>
    ///  The maximum length of a category name.
    /// </summary>
    public const int MaxNameLength = 120;

    /// <summary>
    ///  The message shown when the name is blank or too long.
    /// </summary>
    public const string NameRequiredMessage = "Name is required and must be at most 120 characters.";

    /// <summary>
    ///  The message shown when another category already uses the name.
    /// </summary>
    public const string NameDuplicateMessage = "A Category with this name already exists.";

    /// <summary>
    ///  The message shown when no Kind is chosen or the chosen Kind does not exist.
    /// </summary>
    public const string KindRequiredMessage = "Kind is required.";

    /// <summary>
    ///  The message shown when deleting a category that is assigned to an Activity Type.
    /// </summary>
    public const string InUseMessage = "This Category is assigned to Activity Types and cannot be deleted. Refresh the list.";

    #endregion constants

    #region properties

    /// <summary>
    ///  Gets or sets the category identifier.
    /// </summary>
    public int Id { get; set; }

    /// <summary>
    ///  Gets or sets a value indicating whether the category has not been saved.
    /// </summary>
    public bool IsNew { get; set; } = true;

    /// <summary>
    ///  Gets or sets the category name, unique across categories (case-insensitive).
    /// </summary>
    public string Name { get; set; } = "";

    /// <summary>
    ///  Gets or sets the identifier of the category's Kind; <see langword="null"/> for categories
    ///  that have not been assigned one yet.
    /// </summary>
    public int? KindId { get; set; }

    /// <summary>
    ///  Gets or sets the name of the category's Kind.
    /// </summary>
    public string? KindName { get; set; }

    /// <summary>
    ///  Gets a value indicating whether the category still needs a Kind assigned.
    /// </summary>
    public bool IsKindMissing => this.KindId == null;

    /// <summary>
    ///  Gets or sets the number of Activity Types assigned to the category.
    /// </summary>
    public int ActivityTypeCount { get; set; }

    /// <summary>
    ///  Gets or sets the number of Activities whose type is assigned to the category.
    /// </summary>
    public int ActivityCount { get; set; }

    /// <summary>
    ///  Gets or sets when the category was created.
    /// </summary>
    public DateTime CreatedDate { get; set; }

    /// <summary>
    ///  Gets or sets who created the category.
    /// </summary>
    public string CreatedBy { get; set; } = "";

    /// <summary>
    ///  Gets or sets when the category was last updated.
    /// </summary>
    public DateTime UpdatedDate { get; set; }

    /// <summary>
    ///  Gets or sets who last updated the category.
    /// </summary>
    public string UpdatedBy { get; set; } = "";

    /// <summary>
    ///  Gets a value indicating whether the category is assigned to any type or activity.
    /// </summary>
    public bool IsInUse => this.ActivityTypeCount > 0 || this.ActivityCount > 0;

    #endregion properties

    #region public methods

    /// <summary>
    ///  Creates an editable copy of the category.
    /// </summary>
    /// <returns>
    ///  A shallow copy of this category.</returns>
    public ActivityCategory Draft() => (ActivityCategory)this.MemberwiseClone();

    /// <summary>
    ///  Trims the name and checks that it is present and not too long, and that a Kind is chosen.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    ///  Thrown when the name is blank or longer than <see cref="MaxNameLength"/>, or no Kind is chosen.</exception>
    public void Validate()
    {
        this.Name = (this.Name ?? "").Trim();
        if (this.Name.Length == 0 || this.Name.Length > MaxNameLength)
        {
            throw new InvalidOperationException(NameRequiredMessage);
        }

        if (this.KindId == null)
        {
            throw new InvalidOperationException(KindRequiredMessage);
        }
    }

    #endregion public methods
}

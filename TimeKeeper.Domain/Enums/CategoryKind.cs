namespace TimeKeeper.Domain.Enums;

/// <summary>
///  The system-defined kinds of Activity Category. Values match the Ids seeded in
///  dbo.ActivityCategoryKinds. Only <c>ActivityCapabilityPolicy</c> may map a kind to behavior.
/// </summary>
/// <remarks>
///  To add a kind: insert a row in dbo.ActivityCategoryKinds via a SQL script, add the matching
///  member here, and decide its behavior in the policy.</remarks>
public enum CategoryKind
{
    Code = 1,
    Meeting = 2,
    TimeOff = 3,
    Other = 4
}

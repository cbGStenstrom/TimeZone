namespace TimeKeeper.App.Api.Utilities;

/// <summary>
///  Creates stable identities for rendered controls.
/// </summary>
public static class StringUtilities
{
    #region public

    /// <summary>
    ///  Returns a unique HTML control identity.
    /// </summary>
    /// <returns>An identity beginning with a letter.</returns>
    public static string CreateControlId() => $"control_{Guid.NewGuid():N}";

    #endregion public
}

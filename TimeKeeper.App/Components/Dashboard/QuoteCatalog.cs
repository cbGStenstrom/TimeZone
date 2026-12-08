namespace TimeKeeper.App.Components.Dashboard;

/// <summary>
///  The quotes shown by the dashboard quote tile. Add or edit entries here.
/// </summary>
public static class QuoteCatalog
{
    #region properties

    /// <summary>
    ///  Gets the available quotes.
    /// </summary>
    public static IReadOnlyList<string> Quotes { get; } =
    [
        "Progress lives in the details.",
        "Small steps, taken daily, build great things.",
        "Make it work, make it right, make it fast.",
        "Focus on the next step, not the whole staircase.",
        "Well begun is half done."
    ];

    #endregion properties

    #region public

    /// <summary>
    ///  Picks the quote for a date so it stays stable through the day.
    /// </summary>
    /// <param name="date">The local date.</param>
    /// <returns>The quote.</returns>
    public static string ForDate(DateOnly date) => Quotes[date.DayNumber % Quotes.Count];

    #endregion public
}

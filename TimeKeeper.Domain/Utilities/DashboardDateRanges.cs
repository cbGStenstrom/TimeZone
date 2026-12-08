namespace TimeKeeper.Domain.Utilities;

/// <summary>
///  Preset local date ranges for the dashboard.
/// </summary>
public static class DashboardDateRanges
{
    #region public

    /// <summary>
    ///  Gets the work week (Saturday to Friday) before the one containing <paramref name="today"/>.
    /// </summary>
    /// <param name="today">The local date treated as today.</param>
    /// <returns>The inclusive start and end.</returns>
    public static (DateOnly Start, DateOnly End) LastWeek(DateOnly today)
    {
        (DateOnly start, _) = ThisWeek(today);
        return (start.AddDays(-7), start.AddDays(-1));
    }

    /// <summary>
    ///  Gets the work week (Saturday to Friday) containing <paramref name="today"/>.
    /// </summary>
    /// <param name="today">The local date treated as today.</param>
    /// <returns>The inclusive start and end.</returns>
    public static (DateOnly Start, DateOnly End) ThisWeek(DateOnly today)
    {
        int daysSinceSaturday = ((int)today.DayOfWeek + 1) % 7;
        DateOnly start = today.AddDays(-daysSinceSaturday);
        return (start, start.AddDays(6));
    }

    /// <summary>
    ///  Gets a range containing only <paramref name="today"/>.
    /// </summary>
    /// <param name="today">The local date treated as today.</param>
    /// <returns>The inclusive start and end.</returns>
    public static (DateOnly Start, DateOnly End) Today(DateOnly today) => (today, today);

    #endregion public
}

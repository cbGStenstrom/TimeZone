using System.Globalization;
using System.Text;
using Microsoft.AspNetCore.Components;

namespace TimeKeeper.App.Components.Dashboard;

/// <summary>
///  A themed tile showing a quote over a gears illustration drawn with theme-colored SVG.
/// </summary>
public partial class QuoteTile : ComponentBase
{
    #region parameters

    /// <summary>
    ///  Gets or sets the quote text.
    /// </summary>
    [Parameter]
    public string Quote { get; set; } = "";

    #endregion parameters

    #region properties

    /// <summary>
    ///  Gets the gears drawn in the illustration.
    /// </summary>
    private List<Gear> Gears { get; } =
    [
        new Gear(120, 110, 62, 52, 16),
        new Gear(40, 60, 34, 28, 10),
        new Gear(170, 30, 26, 21, 8)
    ];

    #endregion properties

    #region private

    /// <summary>
    ///  Builds the outline of a toothed gear.
    /// </summary>
    /// <param name="gear">The gear.</param>
    /// <returns>The SVG path data.</returns>
    private string BuildGearPath(Gear gear)
    {
        StringBuilder path = new();
        int steps = gear.Teeth * 4;

        for (int i = 0; i < steps; i++)
        {
            // WHAT: Alternate two outer and two inner points per tooth.
            // WHY:  Produces a square-toothed outline from simple polar coordinates.
            double radius = (i % 4) is 1 or 2 ? gear.OuterRadius : gear.InnerRadius;
            double angle = 2 * Math.PI * i / steps;
            double x = gear.CenterX + radius * Math.Cos(angle);
            double y = gear.CenterY + radius * Math.Sin(angle);
            path.Append(i == 0 ? "M" : "L")
                .Append(x.ToString("0.##", CultureInfo.InvariantCulture)).Append(' ')
                .Append(y.ToString("0.##", CultureInfo.InvariantCulture)).Append(' ');
        }

        return path.Append('Z').ToString();
    }

    #endregion private

    #region nested types

    /// <summary>
    ///  Describes one gear.
    /// </summary>
    /// <param name="CenterX">The center x.</param>
    /// <param name="CenterY">The center y.</param>
    /// <param name="OuterRadius">The tooth tip radius.</param>
    /// <param name="InnerRadius">The tooth root radius.</param>
    /// <param name="Teeth">The number of teeth.</param>
    private record Gear(double CenterX, double CenterY, double OuterRadius, double InnerRadius, int Teeth);

    #endregion nested types
}

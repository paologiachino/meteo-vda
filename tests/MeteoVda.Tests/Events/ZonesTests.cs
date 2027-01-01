using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using MeteoVda.Web.Events;

namespace MeteoVda.Tests.Events;

public sealed partial class ZonesTests
{
    [Theory]
    [InlineData("Quart", 550.0, "Fondovalle Aosta")]
    [InlineData("Quart", 900.0, "Saint-Barthélemy")]
    [InlineData("Quart", null, "Saint-Barthélemy")]
    [InlineData("Courmayeur", 3300.0, "Valdigne")]
    [InlineData("Gressoney-Saint-Jean", 500.0, "Valle del Lys")]
    [InlineData("SAINT RHEMY EN BOSSES", 2000.0, "Gran San Bernardo")]
    [InlineData("Étroubles", 1300.0, "Gran San Bernardo")]
    [InlineData("Ivrea", 250.0, null)]
    [InlineData(null, 1000.0, null)]
    public void A_station_is_in_the_zone_of_the_maps(string? municipality, double? elevation, string? zone) =>
        Assert.Equal(zone, Zones.Of(Place(municipality, elevation, 45.7, 7.3)));

    [Theory]
    [InlineData(45.74, 7.12, "Saint-Nicolas e Sarre")]
    [InlineData(45.68, 7.12, "Valgrisenche")]
    [InlineData(null, null, "Valgrisenche")] // the first that has it
    public void The_position_decides_on_both_sides_of_the_valley(double? latitude, double? longitude, string zone) =>
        Assert.Equal(zone, Zones.Of(Place("Avise", 1900, latitude, longitude)));

    /// <summary>One script writes them for the service and for the website.</summary>
    [Fact]
    public void They_are_those_of_the_website()
    {
        var website = Website();

        Assert.Equal(17, ZoneData.All.Count);
        Assert.Equal(
            ZoneWritten().Matches(website).Select(m => string.Join('|', QuotedText().Matches(m.Value).Select(q => q.Groups[2].Value)) + '|' + m.Groups["below"].Value),
            ZoneData.All.Select(z => string.Join('|', [z.Name, .. z.Municipalities, z.Corners, z.Below?.ToString(CultureInfo.InvariantCulture) ?? "null"])));
        Assert.Contains(string.Create(CultureInfo.InvariantCulture,
            $"{{ west: {ZoneData.West}, north: {ZoneData.North}, scaleX: {ZoneData.ScaleX}, scaleY: {ZoneData.ScaleY} }}"), website, StringComparison.Ordinal);
    }

    private static StationPlace Place(string? municipality, double? elevation, double? latitude, double? longitude) =>
        new(1, "S1", latitude, longitude, elevation, municipality);

    private static string Website([CallerFilePath] string thisFile = "") =>
        File.ReadAllText(Path.Combine(Path.GetDirectoryName(thisFile)!, "../../../frontend/src/app/shared/zones/zones.data.ts"));

    [GeneratedRegex(@"name: .*?below: (?<below>null|\d+),.*?corners:\s*'[^']*'", RegexOptions.Singleline)]
    private static partial Regex ZoneWritten();

    [GeneratedRegex("""(['"])(.*?)\1""")]
    private static partial Regex QuotedText();
}

using System.Globalization;
using System.Text;

namespace MeteoVda.Web.Events;

/// <summary>In which zone of the maps a station is: a side valley, a slope, or a piece of the valley floor. As zones.ts of the website.</summary>
public static class Zones
{
    /// <summary>By municipality, as it can be written in different ways.</summary>
    private static readonly ILookup<string, ZoneDrawn> Homes =
        ZoneData.All.SelectMany(z => z.Municipalities.Select(m => (Key: Plain(m), Zone: z))).ToLookup(h => h.Key, h => h.Zone);

    /// <summary>Its name, or null when the municipality is not known, or is not of the region.</summary>
    public static string? Of(StationPlace station)
    {
        var homes = Homes[Plain(station.Municipality ?? "")].ToList();
        // More than one slope: the municipality is on both sides of the main valley
        var zone = homes.Find(z => station.ElevationMeters < z.Below)
            ?? homes.Find(z => z.Below is null && station is { Latitude: { } latitude, Longitude: { } longitude } && Has(z, latitude, longitude))
            ?? homes.Find(z => z.Below is null);
        return zone?.Name;
    }

    /// <summary>Lower case, without accents, and a space for all that is not a letter.</summary>
    private static string Plain(string name)
    {
        var plain = new StringBuilder();
        foreach (var letter in name.Normalize(NormalizationForm.FormD).Where(c => char.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark))
        {
            if (char.IsAsciiLetter(letter))
            {
                plain.Append(char.ToLowerInvariant(letter));
            }
            else if (plain.Length > 0 && plain[^1] != ' ')
            {
                plain.Append(' ');
            }
        }
        return plain.ToString().TrimEnd();
    }

    /// <summary>Whether the point is inside: a line from it crosses the border an odd number of times.</summary>
    private static bool Has(ZoneDrawn zone, double latitude, double longitude)
    {
        var (x, y) = ((longitude - ZoneData.West) * ZoneData.ScaleX, (ZoneData.North - latitude) * ZoneData.ScaleY);
        var corners = zone.Corners.Split(' ').Select(c => c.Split(',').Select(n => double.Parse(n, CultureInfo.InvariantCulture)).ToArray()).ToList();
        return corners.Zip([.. corners.Skip(1), corners[0]], (one, next) =>
            one[1] > y != next[1] > y && x < one[0] + ((y - one[1]) * (next[0] - one[0]) / (next[1] - one[1]))).Count(crosses => crosses) % 2 == 1;
    }
}

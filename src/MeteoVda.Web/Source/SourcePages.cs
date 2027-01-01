using System.Globalization;
using System.Text.RegularExpressions;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;

namespace MeteoVda.Web.Source;

/// <summary>Reads the pages of the source (docs/source-notes.md). What is not as expected is said, not guessed.</summary>
public static partial class SourcePages
{
    /// <summary>The session's token, or null: a page without it is a login or an error page.</summary>
    public static string? Token(string html) =>
        TokenScript().Match(html) is { Success: true } found ? found.Groups[1].Value : null;

    public static IReadOnlyList<ListedStation> Stations(string html)
    {
        var stations = new HtmlParser().ParseDocument(html).QuerySelectorAll("#table-stations tr[data-id]").Select(row =>
        {
            var cells = row.QuerySelectorAll("td");
            return cells.Length >= 3 && int.TryParse(row.GetAttribute("data-id"), NumberStyles.None, CultureInfo.InvariantCulture, out var id)
                ? new ListedStation(id, cells[1].TextContent.Trim(), cells[2].TextContent.Trim())
                : throw new SourceFormatException("A row of the list is not a station");
        }).DistinctBy(s => s.Id).ToList();

        // Never "there are no stations": every one would look closed
        return stations.Count > 0 ? stations : throw new SourceFormatException("The page has no list of stations");
    }

    public static StationDetails Details(string html)
    {
        var details = new Dictionary<string, string>();
        foreach (var label in new HtmlParser().ParseDocument(html).QuerySelectorAll("table.infos th"))
        {
            if (label.NextElementSibling is { LocalName: "td" } value)
            {
                details.TryAdd(label.TextContent.Trim().TrimEnd(':'), value.TextContent.Trim());
            }
        }
        if (details.Count == 0)
        {
            throw new SourceFormatException("The page has no details of a station");
        }

        // Generous limits around the region. One coordinate alone is no use
        var (latitude, longitude) = (Number("Latitudine", 45, 47), Number("Longitudine", 6, 9));
        var located = latitude is not null && longitude is not null;
        return new StationDetails(
            details.GetValueOrDefault("Comune") is { Length: > 0 } municipality ? municipality : null,
            Number("Quota", 0, 5000),
            located ? latitude : null,
            located ? longitude : null);

        double? Number(string label, double min, double max) =>
            FirstNumber().Match(details.GetValueOrDefault(label, "")) is { Success: true } found
            && double.Parse(found.Value.Replace(',', '.'), CultureInfo.InvariantCulture) is var number
            && number >= min && number <= max ? number : null;
    }

    [GeneratedRegex(@"X-CSRF-Token'\s*,\s*'([0-9a-fA-F]+)'")]
    private static partial Regex TokenScript();

    [GeneratedRegex(@"-?[0-9]+(?:[.,][0-9]+)?")]
    private static partial Regex FirstNumber();
}

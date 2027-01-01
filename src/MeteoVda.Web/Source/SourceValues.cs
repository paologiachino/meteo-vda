using System.Text.Json;

namespace MeteoVda.Web.Source;

/// <summary>Reads the values of a station (docs/source-notes.md).</summary>
public static class SourceValues
{
    /// <exception cref="SourceRefusedException">Not an answer: a refusal comes with status 200 too.</exception>
    /// <exception cref="SourceFormatException">An answer in a form never seen.</exception>
    public static IReadOnlyList<Reading> Parse(string json)
    {
        using var document = Document(json);
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("res", out var res)
            || res.ValueKind != JsonValueKind.String || res.GetString() != "OK")
        {
            // Without its text, which could repeat what was sent
            throw new SourceRefusedException("The source refused to give the values");
        }

        var (readings, entries, known) = (new List<Reading>(), 0, 0);
        foreach (var entry in Items(root, "data"))
        {
            entries++;
            if (entry.ValueKind != JsonValueKind.Object || !entry.TryGetProperty("parameter_id", out var id)
                || id.ValueKind != JsonValueKind.Number || !id.TryGetInt32(out var number))
            {
                throw new SourceFormatException("A parameter has no number");
            }
            if (number is < short.MinValue or > short.MaxValue || !Enum.IsDefined((Parameter)number))
            {
                continue;
            }
            known++;
            readings.AddRange(Items(entry, "station_param_values").Select(pair => Read((Parameter)number, pair)));
        }
        // A missing value has its hour, with null: no hours at all is not "nothing was measured".
        // A station that measures only other things is fine
        return entries == 0 || (known > 0 && readings.Count == 0)
            ? throw new SourceFormatException("The answer has no hours")
            : readings;
    }

    private static Reading Read(Parameter parameter, JsonElement pair)
    {
        // The instant comes as 1766584800000 or 1766584800000.0. Up to the year 9999, the last that DateTimeOffset knows
        if (pair.ValueKind != JsonValueKind.Array || pair.GetArrayLength() != 2
            || pair[0].ValueKind != JsonValueKind.Number || !pair[0].TryGetDecimal(out var at)
            || at is < 0 or > 253_402_300_799_999 || at != decimal.Truncate(at)
            || pair[1].ValueKind is not (JsonValueKind.Number or JsonValueKind.Null))
        {
            throw new SourceFormatException($"A value of {parameter.Name()} is not an instant and a number");
        }
        double? value = pair[1].ValueKind == JsonValueKind.Number ? pair[1].GetDouble() : null;
        return new Reading(parameter, DateTimeOffset.FromUnixTimeMilliseconds((long)at), value is { } v && parameter.IsPossible(v) ? v : null);
    }

    private static JsonDocument Document(string json)
    {
        try
        {
            return JsonDocument.Parse(json);
        }
        catch (JsonException)
        {
            throw new SourceRefusedException("The source answered with something that is not data");
        }
    }

    private static JsonElement.ArrayEnumerator Items(JsonElement parent, string name) =>
        parent.TryGetProperty(name, out var items) && items.ValueKind == JsonValueKind.Array
            ? items.EnumerateArray()
            : throw new SourceFormatException($"The answer has no list \"{name}\"");
}

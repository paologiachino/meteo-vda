using System.Text.Json;

namespace MeteoVda.Web.Events;

/// <summary>The names in the API and in the archive: "intense_rain", "low".</summary>
public static class EventNames
{
    public static string Name(this EventType type) => NameOf(type);

    public static string Name(this ElevationBand band) => NameOf(band);

    /// <summary>Null when there is no such type. By name only: Enum.TryParse would take numbers too.</summary>
    public static EventType? Type(string name) => Of<EventType>(name);

    public static ElevationBand? Band(string name) => Of<ElevationBand>(name);

    private static T? Of<T>(string name)
        where T : struct, Enum
    {
        foreach (var value in Enum.GetValues<T>())
        {
            if (NameOf(value) == name)
            {
                return value;
            }
        }
        return null;
    }

    private static string NameOf<T>(T value)
        where T : struct, Enum => JsonNamingPolicy.SnakeCaseLower.ConvertName(value.ToString());
}

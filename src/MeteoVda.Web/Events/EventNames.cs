using System.Text.Json;

namespace MeteoVda.Web.Events;

/// <summary>The names in the API and in the archive: "intense_rain".</summary>
public static class EventNames
{
    public static string Name(this EventType type) => JsonNamingPolicy.SnakeCaseLower.ConvertName(type.ToString());

    /// <summary>Null when there is no such type. By name only: Enum.TryParse would take numbers too.</summary>
    public static EventType? Type(string name)
    {
        foreach (var type in Enum.GetValues<EventType>())
        {
            if (type.Name() == name)
            {
                return type;
            }
        }
        return null;
    }
}

namespace MeteoVda.Web.Events;

public enum EventType
{
    Snowfall,
    IntenseRain,
    ProlongedRain,
    Heat,
    Foehn,
}

public sealed record StationPlace(int Id, string Name, double? Latitude, double? Longitude, double? ElevationMeters, string? Municipality);

/// <summary>A number measured, or added up from what was measured, and the last hour it is about.</summary>
public sealed record Amount(string Name, string Unit, double Value, DateTimeOffset At);

/// <summary>What one station measured of an event, from its first hour to its last. The first amount orders the stations.</summary>
/// <param name="MayBeSnow">Of rain: it is not known how cold it was.</param>
public sealed record Spell(DateTimeOffset Start, DateTimeOffset End, IReadOnlyList<Amount> Amounts, bool MayBeSnow = false);

public sealed record StationSpell(StationPlace Station, Spell Spell);

/// <param name="WithFoehn">Of the heat: foehn blew in the same days.</param>
public sealed record NaturalEvent(
    EventType Type, DateTimeOffset Start, DateTimeOffset End, bool WithFoehn, IReadOnlyList<StationSpell> Stations);

namespace MeteoVda.Web.Events;

public enum EventType
{
    Snowfall,
    IntenseRain,
    ProlongedRain,
    Heat,
    Foehn,
}

/// <summary>Below 1000 m; from 1000 to 2000, both included; above. As in the pages.</summary>
public enum ElevationBand
{
    Low,
    Middle,
    High,
}

public sealed record StationPlace(int Id, string Name, double? Latitude, double? Longitude, double? ElevationMeters);

/// <summary>A number measured, or added up from what was measured, and the last hour it is about.</summary>
public sealed record Amount(string Name, string Unit, double Value, DateTimeOffset At);

/// <summary>What one station measured of an event, from its first hour to its last. The first amount orders the stations.</summary>
/// <param name="MayBeSnow">Of rain: it is not known how cold it was.</param>
public sealed record Spell(DateTimeOffset Start, DateTimeOffset End, IReadOnlyList<Amount> Amounts, bool MayBeSnow = false);

public sealed record StationSpell(StationPlace Station, Spell Spell);

/// <param name="Band">Of the heat.</param>
/// <param name="Confirmed">False for a foehn seen by too few stations.</param>
/// <param name="WithFoehn">Of the heat: a confirmed foehn blew in the same days.</param>
public sealed record NaturalEvent(
    EventType Type, DateTimeOffset Start, DateTimeOffset End, ElevationBand? Band, bool Confirmed, bool WithFoehn, IReadOnlyList<StationSpell> Stations);

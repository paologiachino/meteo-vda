namespace MeteoVda.Web.Source;

public sealed record ListedStation(int Id, string Name, string Network);

public sealed record StationDetails(string? Municipality, double? ElevationMeters, double? Latitude, double? Longitude);

/// <summary>One hour of one parameter; no value when the source says it is missing.</summary>
public sealed record Reading(Parameter Parameter, DateTimeOffset At, double? Value);

/// <summary>The source does not want, or is not able, to answer: whoever is asking stops.</summary>
public sealed class SourceRefusedException(string message) : Exception(message);

/// <summary>The source answered, but not in the form expected: this one answer is skipped.</summary>
public sealed class SourceFormatException(string message) : Exception(message);

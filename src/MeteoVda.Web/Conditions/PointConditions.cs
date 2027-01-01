using System.Text.Json.Serialization;
using MeteoVda.Web.Data;
using MeteoVda.Web.Source;

namespace MeteoVda.Web.Conditions;

public sealed record Point(double Latitude, double Longitude, double? ElevationMeters);

/// <summary>A station with a position and what it measured lately, each parameter in order of time.</summary>
public sealed record StationData(
    int Id, string Name, double Latitude, double Longitude, double? ElevationMeters, IReadOnlyDictionary<Parameter, IReadOnlyList<HourValue>> Hours);

/// <summary>A station and what it measured lately, each parameter in order of time.</summary>
public sealed record StationHours(int Id, IReadOnlyDictionary<Parameter, IReadOnlyList<HourValue>> Hours);

/// <summary>What is known near a point. Null is "no data", never zero.</summary>
public sealed record PointConditions(
    CurrentConditions Current,
    [property: JsonPropertyName("last_24_hours")] PeriodConditions Last24Hours,
    [property: JsonPropertyName("last_72_hours")] PeriodConditions Last72Hours);

public sealed record CurrentConditions(
    CurrentValue? Temperature, CurrentValue? Humidity, CurrentValue? SnowDepth, CurrentValue? WindSpeed, CurrentValue? WindDirection, CurrentValue? Precipitation);

public sealed record PeriodConditions(PeriodRange? Temperature, PeriodTotal? Precipitation, PeriodChange? SnowDepthChange);

public sealed record MeasuringStation(int Id, string Name, double Latitude, double Longitude, double? ElevationM);

/// <summary>The difference is the station's elevation less the point's; null when the point has none.</summary>
public sealed record CurrentValue(
    double Value, string Unit, DateTimeOffset MeasuredAt, MeasuringStation Station, double DistanceKm, double? ElevationDifferenceM);

public sealed record PeriodRange(
    double Min, double Max, string Unit, int Hours, DateTimeOffset FirstMeasuredAt, DateTimeOffset LastMeasuredAt, MeasuringStation Station, double DistanceKm, double? ElevationDifferenceM);

public sealed record PeriodTotal(
    double Total, string Unit, int Hours, DateTimeOffset FirstMeasuredAt, DateTimeOffset LastMeasuredAt, MeasuringStation Station, double DistanceKm, double? ElevationDifferenceM);

/// <summary>From the first hour of the first median to the last of the second.</summary>
public sealed record PeriodChange(
    double Value, string Unit, DateTimeOffset FirstMeasuredAt, DateTimeOffset LastMeasuredAt, MeasuringStation Station, double DistanceKm, double? ElevationDifferenceM);

using MeteoVda.Web.Data;
using MeteoVda.Web.Source;

namespace MeteoVda.Web.Api;

/// <summary>What the archive holds: how far back, from how many stations, which values, how much space.</summary>
public static class ArchiveEndpoint
{
    public static void MapArchive(this IEndpointRouteBuilder api) =>
        api.MapGet("/archive", async (ArchiveContents contents, CancellationToken cancellationToken) =>
                Results.Ok(AnswerOf(await contents.GetAsync(cancellationToken))))
            .WithSummary("What the archive holds")
            .WithDescription("""
                Counted at "calculated_at", which is after the last collection, or at the first question after a restart, which then
                takes some seconds. "active": the stations in the source's list. "measured": those with measurements, also if they
                are not in the list any more. The years are of the place. "growth_bytes_per_year" is an estimate from the last 365
                days, null with less than 30 days of measurements.
                """)
            .Produces<ArchiveAnswer>();

    private static ArchiveAnswer AnswerOf(Contents contents) => new(
        Attribution.Region,
        contents.CalculatedAt,
        contents.Parameters.Min(p => p.First),
        new(contents.ActiveStations, contents.MeasuredStations),
        contents.Parameters.Sum(p => p.Measurements),
        [.. contents.Parameters.Select(p => new Measured(
            p.Parameter.Name(), p.Parameter.Unit(), p.Stations, p.Measurements, p.First, p.Last,
            [.. p.Years.Select(y => new MeasuredYear(y.Year, y.Stations, y.Measurements))]))],
        new(contents.Size.Database, contents.Size.Measurements, contents.Size.Events, contents.Size.GrowthPerYear));

    private sealed record ArchiveAnswer(
        Attribution Source, DateTimeOffset CalculatedAt, DateTimeOffset? MeasuredSince, StationCount Stations, long Measurements,
        IReadOnlyList<Measured> Parameters, Size Size);

    private sealed record StationCount(int Active, int Measured);

    private sealed record Measured(
        string Name, string Unit, int Stations, long Measurements, DateTimeOffset? FirstMeasuredAt, DateTimeOffset? LastMeasuredAt,
        IReadOnlyList<MeasuredYear> Years);

    private sealed record MeasuredYear(int Year, int Stations, long Measurements);

    private sealed record Size(long DatabaseBytes, long MeasurementsBytes, long EventsBytes, long? GrowthBytesPerYear);
}

using System.ComponentModel;
using MeteoVda.Web.Collector;
using MeteoVda.Web.Conditions;
using MeteoVda.Web.Data;
using MeteoVda.Web.Source;
using Microsoft.AspNetCore.Mvc;
using Microsoft.OpenApi;

namespace MeteoVda.Web.Api;

/// <summary>The stations and what each one measured.</summary>
public static class StationsEndpoints
{
    /// <summary>For one station: at most three requests to the source, five seconds apart.</summary>
    private static readonly TimeSpan ReadingLimit = TimeSpan.FromSeconds(45);

    public static void MapStations(this IEndpointRouteBuilder api)
    {
        api.MapGet("/stations", ListAsync)
            .WithSummary("The active stations, with the last measurement of each parameter")
            .Produces<StationsAnswer>();
        api.MapGet("/stations/latest", LatestAsync)
            .WithSummary("What every active station measured last")
            .WithDescription("""
                By number of station, also those that measured nothing. "values": the last of each parameter, if of the last 24 hours,
                with its instant: up to 6 hours old it can be called current. "precipitation_24_hours": the total of the "hours"
                measured, at least half of them. "snow_change": between medians of 6 hours, the later ending with the last value.
                "snow_largest_step_72_hours": the largest difference between two consecutive hours, as measured.
                "snow_suspicious_jump_72_hours": the largest sudden change that is more likely the sensor than the snow: over 30 cm, or
                over 10 and not yet confirmed by the 6 hours after; null without any. Values that come back within 6 hours are neither
                a jump nor in "snow_change". Otherwise null is "no data", never zero.
                """)
            .Produces<LatestAnswer>();
        api.MapGet("/stations/{id:int}/series", SeriesAsync)
            .WithSummary("What a station measured, by hour or by day")
            .WithDescription("""
                "parameter": temperature, humidity, snow_depth, wind_speed, wind_direction or precipitation. "from" (included) and
                "to" (excluded): ISO 8601 with an offset, at most 366 days apart. "step": hour, or day of Europe/Rome, which gives
                min, max and mean, or for precipitation the total. Only what was measured is there: a missing hour or day is absent.
                """)
            .Produces<SeriesDescription>()
            .AddOpenApiOperationTransformer((operation, _, _) =>
            {
                // They are all required: they can be null here only to say what is wrong with them
                foreach (var parameter in operation.Parameters?.OfType<OpenApiParameter>() ?? [])
                {
                    parameter.Required = true;
                }
                return Task.CompletedTask;
            })
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound);
        api.MapPost("/stations/{id:int}/read", ReadAsync)
            .WithSummary("Reads a station from the source now, instead of at the next collection")
            .WithDescription("""
                It answers when the station was read, which can take some seconds. "read" is false when it was read less than an hour
                ago: the measurements are hourly, and the source was not asked. At most 10 readings an hour in all, whoever asks.
                503: not now, since the collection is off or under way, or the source does not answer.
                """)
            .Produces<ReadAnswer>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);
    }

    private static async Task<IResult> ReadAsync(int id, [FromServices] Collection? collection, CancellationToken cancellationToken)
    {
        if (collection is null)
        {
            return NotNow("The collection is off.");
        }
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(ReadingLimit);
        try
        {
            return await collection.ReadStationAsync(id, limit.Token) switch
            {
                (StationReading.Read, { } at) => Results.Ok(new ReadAnswer(true, at)),
                (StationReading.AlreadyRead, { } at) => Results.Ok(new ReadAnswer(false, at)),
                (StationReading.Unknown, _) => Results.Problem("There is no such station.", statusCode: StatusCodes.Status404NotFound),
                (StationReading.TooMany, _) => Results.Problem("Too many stations were read on request in the last hour.", statusCode: StatusCodes.Status429TooManyRequests),
                (StationReading.NotCollected, _) => NotNow("The station waits for its first collection."),
                (StationReading.Busy, _) => NotNow("The source is being read."),
                _ => NotNow("The source does not answer."),
            };
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return NotNow("The source does not answer in time.");
        }

        static IResult NotNow(string detail) => Results.Problem(detail, statusCode: StatusCodes.Status503ServiceUnavailable);
    }

    private static async Task<IResult> ListAsync(ArchiveQueries archive, CancellationToken cancellationToken) =>
        Results.Ok(new StationsAnswer(Attribution.Region,
        [
            .. (await archive.StationsAsync(cancellationToken)).Select(s => new Station(
                s.Id, s.Name, s.Network, s.Municipality, s.Latitude, s.Longitude, s.ElevationMeters,
                [.. s.Measured.Select(m => new Measured(m.Parameter.Name(), m.Parameter.Unit(), m.At))])),
        ]));

    private static async Task<IResult> LatestAsync(ArchiveQueries archive, TimeProvider time, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        var stations = await archive.MeasuredAsync(now - ConditionsRules.Reach, now, cancellationToken);
        return Results.Ok(new LatestAnswer(Attribution.Region, [.. stations.Select(s => LatestConditions.Of(s, now))]));
    }

    private static async Task<IResult> SeriesAsync(
        int id, string? parameter, string? from, string? to, string? step, ArchiveQueries archive, CancellationToken cancellationToken)
    {
        // By name only: Enum.TryParse would take numbers too
        if (Enum.GetValues<Parameter>().Where(p => p.Name() == parameter).ToArray() is not [var asked])
        {
            return Problems.Invalid($"\"parameter\" must be one of: {string.Join(", ", Enum.GetValues<Parameter>().Select(p => p.Name()))}.");
        }
        if (step is not ("hour" or "day"))
        {
            return Problems.Invalid("\"step\" must be hour or day.");
        }
        var (start, end, problem) = Period.Read(from, to);
        if (problem is not null)
        {
            return Problems.Invalid(problem);
        }
        if (step == "day" && asked == Parameter.WindDirection)
        {
            return Problems.Invalid("wind_direction has no daily series: the mean of directions means nothing.");
        }
        if (!await archive.StationExistsAsync(id, cancellationToken))
        {
            return Results.Problem("There is no such station.", statusCode: StatusCodes.Status404NotFound);
        }

        if (step == "hour")
        {
            return Answer(await archive.HoursAsync(id, asked, start, end, cancellationToken));
        }
        var days = await archive.DaysAsync(id, asked, start, end, cancellationToken);
        return asked == Parameter.Precipitation
            ? Answer([.. days.Select(d => new DayTotal(d.Date, d.Hours, d.Total))])
            : Answer([.. days.Select(d => new DayRange(d.Date, d.Hours, d.Min, d.Max, d.Mean))]);

        IResult Answer<T>(IReadOnlyList<T> values) =>
            Results.Ok(new SeriesAnswer<T>(Attribution.Region, id, asked.Name(), asked.Unit(), step, values));
    }

    private sealed record ReadAnswer(bool Read, DateTimeOffset ReadAt);

    private sealed record StationsAnswer(Attribution Source, IReadOnlyList<Station> Stations);

    private sealed record LatestAnswer(Attribution Source, IReadOnlyList<LatestConditions> Stations);

    private sealed record Station(
        int Id, string Name, string Network, string? Municipality, double? Latitude, double? Longitude, double? ElevationM,
        IReadOnlyList<Measured> Parameters);

    private sealed record Measured(string Name, string Unit, DateTimeOffset LastMeasuredAt);

    private sealed record SeriesAnswer<T>(Attribution Source, int StationId, string Parameter, string Unit, string Step, IReadOnlyList<T> Values);

    // For the description only: one form for the three
    private sealed record SeriesDescription(
        Attribution Source, int StationId, string Parameter, string Unit, string Step, IReadOnlyList<SeriesValue> Values);

    [Description("By hour: at, value. By day: date, hours, min, max, mean; for precipitation date, hours, total.")]
    private sealed record SeriesValue
    {
        public DateTimeOffset At { get; init; }

        public float Value { get; init; }

        public DateOnly Date { get; init; }

        public int Hours { get; init; }

        public float Min { get; init; }

        public float Max { get; init; }

        public double Mean { get; init; }

        public double Total { get; init; }
    }

    private sealed record DayRange(DateOnly Date, int Hours, float Min, float Max, double Mean);

    private sealed record DayTotal(DateOnly Date, int Hours, double Total);
}

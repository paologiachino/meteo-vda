using MeteoVda.Web.Conditions;
using MeteoVda.Web.Data;
using MeteoVda.Web.Events;
using Microsoft.OpenApi;

namespace MeteoVda.Web.Api;

/// <summary>The natural events found in the measurements.</summary>
public static class EventsEndpoints
{
    private static readonly string Types = string.Join(", ", Enum.GetValues<EventType>().Select(t => t.Name()));

    public static void MapEvents(this IEndpointRouteBuilder api) => api.MapGet("/events", ListAsync)
        .WithSummary("Snowfalls, intense or prolonged rain, unusual heat and foehn, the latest first")
        .WithDescription("""
            Those that touch the period: "from" (included) and "to" (excluded), ISO 8601 with an offset, at most 366 days apart.
            "type", if given: snowfall, intense_rain, prolonged_rain, heat or foehn. Found by rules in measurements that nobody
            validated: they are not official warnings. "calculated_at" is null before the first calculation, "measured_since" is the
            first hour of the archive. "ongoing": it was still so in the last 6 hours; for heat, yesterday or today. "confirmed" is
            false for a foehn seen by fewer stations than its threshold.
            "may_be_snow", of rain: nobody measured how cold it was. "end" is the last hour; of heat, the midnight after the last day.
            The first of the "amounts" of a station tells how strong it was there; of heat, how much its highest temperature
            was over the mean of the same days in the other years of the archive.
            "elevation_m" of a station is null when the source does not say it.
            """)
        .Produces<EventsAnswer>()
        .AddOpenApiOperationTransformer((operation, _, _) =>
        {
            // As for the series: they can be null here only to say what is wrong with them
            foreach (var parameter in operation.Parameters?.OfType<OpenApiParameter>().Where(p => p.Name != "type") ?? [])
            {
                parameter.Required = true;
            }
            return Task.CompletedTask;
        })
        .ProducesProblem(StatusCodes.Status400BadRequest);

    private static async Task<IResult> ListAsync(
        string? from, string? to, string? type, EventArchive archive, TimeProvider time, CancellationToken cancellationToken)
    {
        var asked = type is null ? null : EventNames.Type(type);
        if (type is not null && asked is null)
        {
            return Problems.Invalid($"\"type\" must be one of: {Types}.");
        }
        var (start, end, problem) = Period.Read(from, to);
        if (problem is not null)
        {
            return Problems.Invalid(problem);
        }

        var found = await archive.FindAsync(asked, start, end, cancellationToken);
        var now = time.GetUtcNow();
        var today = PlaceTime.Midnight(PlaceTime.Day(now));
        return Results.Ok(new EventsAnswer(Attribution.Region, found.CalculatedAt, found.MeasuredSince, [.. found.Events.Select(e => new Event(
            e.Type.Name(), e.Start, e.End,
            // Decided now: if the collection stops, nothing goes on for ever
            e.End >= (e.Type == EventType.Heat ? today : now - ConditionsRules.Recent),
            e.Confirmed, e.WithFoehn,
            [.. e.Stations.Select(s => new EventStation(s.Station.Id, s.Station.Name, s.Station.ElevationMeters, s.Spell.Start, s.Spell.End, s.Spell.MayBeSnow, s.Spell.Amounts))]))]));
    }

    private sealed record EventsAnswer(Attribution Source, DateTimeOffset? CalculatedAt, DateTimeOffset? MeasuredSince, IReadOnlyList<Event> Events);

    private sealed record Event(
        string Type, DateTimeOffset Start, DateTimeOffset End, bool Ongoing, bool Confirmed, bool WithFoehn,
        IReadOnlyList<EventStation> Stations);

    private sealed record EventStation(
        int Id, string Name, double? ElevationM, DateTimeOffset Start, DateTimeOffset End, bool MayBeSnow,
        IReadOnlyList<Amount> Amounts);
}

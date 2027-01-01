using System.Text.Json;
using MeteoVda.Web.Data;
using MeteoVda.Web.Events;

namespace MeteoVda.Web.Api;

/// <summary>
/// The thresholds of the events, which the owner corrects in the website. There is no login: a
/// change is within limits and kept with those before, and only JSON is read, which another website
/// open in the same browser cannot send, since no CORS header allows it.
/// </summary>
public static class ThresholdsEndpoints
{
    public static void MapThresholds(this IEndpointRouteBuilder api)
    {
        api.MapGet("/events/thresholds", ListAsync)
            .WithSummary("From when on something is an event")
            .WithDescription("""
                The thresholds in use, with the initial ones and the limits of each, and the latest 100 changes. "id" is the version,
                null while they are the initial ones. "whole": only whole numbers. The names of the heat have the band and the month.
                """)
            .Produces<Thresholds>();
        api.MapPut("/events/thresholds", SaveAsync)
            .WithSummary("Changes the thresholds and finds the events again")
            .WithDescription("""
                All the thresholds together, by name, with the "id" of those that were changed in "based_on". It answers after some
                seconds, with the events of the last 365 days, by type, before and after. If the events cannot be found, nothing is
                saved. 400: a wrong value, with its name. 409: others were saved meanwhile. 503: a calculation is under way.
                """)
            .Accepts<Question>("application/json")
            .Produces<Saved>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status413PayloadTooLarge)
            .ProducesProblem(StatusCodes.Status415UnsupportedMediaType)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);
    }

    private static async Task<IResult> ListAsync(EventArchive archive, CancellationToken cancellationToken)
    {
        var history = await archive.ThresholdsAsync(cancellationToken);
        return Results.Ok(new Thresholds(
            history.Id, history.SavedAt,
            [.. EventThresholds.Fields.Select(f => new Field(f.Name, f.Unit, history.Values[f.Name], f.Initial, f.Min, f.Max, f.Whole))],
            history.Changes));
    }

    private static async Task<IResult> SaveAsync(HttpRequest request, EventCalculation events, CancellationToken cancellationToken)
    {
        // The framework lets a body without a type through
        if (!request.HasJsonContentType())
        {
            return Results.Problem("The body must be JSON.", statusCode: StatusCodes.Status415UnsupportedMediaType);
        }
        if (await SmallBody.ReadAsync(request, cancellationToken) is not { } body)
        {
            return SmallBody.TooLarge();
        }
        var (basedOn, values, problem) = Read(body);
        if (problem is not null)
        {
            return Problems.Invalid(problem);
        }
        (var thresholds, problem) = EventThresholds.Read(values);
        if (thresholds is null)
        {
            return Problems.Invalid(problem!);
        }

        var saved = await events.SaveAsync(thresholds, basedOn, cancellationToken);
        return saved.Outcome switch
        {
            SaveOutcome.Changed => Results.Problem("Other thresholds were saved meanwhile.", statusCode: StatusCodes.Status409Conflict),
            SaveOutcome.Busy => Results.Problem("A calculation is under way.", statusCode: StatusCodes.Status503ServiceUnavailable),
            _ => Results.Ok(new Saved(saved.Id, ByName(saved.Before), ByName(saved.After))),
        };
    }

    private static (long? BasedOn, IReadOnlyDictionary<string, double> Values, string? Problem) Read(ReadOnlyMemory<byte> body)
    {
        var values = new Dictionary<string, double>();
        try
        {
            using var document = JsonDocument.Parse(body);
            if (document.RootElement.ValueKind != JsonValueKind.Object
                || !document.RootElement.TryGetProperty("values", out var given) || given.ValueKind != JsonValueKind.Object)
            {
                return (null, values, "\"values\" must be all the thresholds, by name.");
            }
            long? basedOn = null;
            if (!document.RootElement.TryGetProperty("based_on", out var version)
                || (version.ValueKind != JsonValueKind.Null && (basedOn = Id(version)) is null))
            {
                return (null, values, "\"based_on\" must be the \"id\" of the thresholds that were changed, null for the initial ones.");
            }
            foreach (var value in given.EnumerateObject())
            {
                // A NaN is refused as what is out of the limits, which are then told
                values[value.Name] = value.Value.ValueKind == JsonValueKind.Number && value.Value.TryGetDouble(out var number) ? number : double.NaN;
            }
            return (basedOn, values, null);
        }
        // The second: a name that is not valid Unicode
        catch (Exception e) when (e is JsonException or InvalidOperationException)
        {
            return (null, values, "The body must be JSON.");
        }
    }

    private static long? Id(JsonElement version) =>
        version.ValueKind == JsonValueKind.Number && version.TryGetInt64(out var id) ? id : null;

    private static Dictionary<string, int> ByName(IReadOnlyDictionary<EventType, int> events) =>
        events.ToDictionary(e => e.Key.Name(), e => e.Value);

    private sealed record Thresholds(long? Id, DateTimeOffset? SavedAt, IReadOnlyList<Field> Fields, IReadOnlyList<ThresholdChange> Changes);

    private sealed record Field(string Name, string Unit, double Value, double Initial, double Min, double Max, bool Whole);

    private sealed record Saved(long? Id, IReadOnlyDictionary<string, int> Before, IReadOnlyDictionary<string, int> After);

    // For the description only
    private sealed record Question(long? BasedOn, IReadOnlyDictionary<string, double> Values);
}

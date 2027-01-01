using System.Text.Json;
using MeteoVda.Web.Collector;
using MeteoVda.Web.Conditions;
using MeteoVda.Web.Data;
using Microsoft.AspNetCore.Mvc;

namespace MeteoVda.Web.Api;

/// <summary>
/// The conditions near some points. They can be a person's route: they come in the
/// body, never in the address, and are neither stored, nor logged, nor repeated in
/// a refusal. So the body is read here, since the framework logs what it cannot read.
/// </summary>
public static class ConditionsEndpoint
{
    private const int MaxPoints = 50;

    public static void MapConditions(this IEndpointRouteBuilder api) => api.MapPost("/conditions", AnswerAsync)
        .WithSummary("The conditions near some points, from the stations around them")
        .WithDescription("""
            At most 50 points, answered in order. "elevation", in metres, can be left out: then only the distance is checked.
            Each value comes from the nearest station within 15 km and 500 m of height that has it, with its instant and how far
            it is; null is "no data", never zero. Current: measured in the last 6 hours. Periods: at least half of the hours
            measured, with the first and the last of them, which can be well before now. The change in snow depth compares two
            medians of 6 hours, the later ending with the last value. Nothing is estimated. "can_read_stations": whether a station
            can be read again now, with POST /stations/{id}/read.
            """)
        .Accepts<Question>("application/json")
        .Produces<ConditionsAnswer>()
        .ProducesProblem(StatusCodes.Status400BadRequest)
        .ProducesProblem(StatusCodes.Status413PayloadTooLarge);

    private static async Task<IResult> AnswerAsync(HttpRequest request, ArchiveQueries archive, [FromServices] Collection? collection, TimeProvider time,
        CancellationToken cancellationToken)
    {
        if (await SmallBody.ReadAsync(request, cancellationToken) is not { } body)
        {
            return SmallBody.TooLarge();
        }
        var (points, problem) = Read(body);
        if (problem is not null)
        {
            return Problems.Invalid(problem);
        }

        var now = time.GetUtcNow();
        var stations = await archive.MeasuredNearAsync(points, now - ConditionsRules.Reach, now, cancellationToken);
        return Results.Ok(new ConditionsAnswer(Attribution.Region, collection is not null, [.. points.Select(p => NearbyConditions.At(p, stations, now))]));
    }

    private static (IReadOnlyList<Point> Points, string? Problem) Read(ReadOnlyMemory<byte> body)
    {
        try
        {
            using var document = JsonDocument.Parse(body);
            if (document.RootElement.ValueKind != JsonValueKind.Object
                || !document.RootElement.TryGetProperty("points", out var list) || list.ValueKind != JsonValueKind.Array
                || list.GetArrayLength() is < 1 or > MaxPoints)
            {
                return ([], $"\"points\" must be a list of 1 to {MaxPoints} points.");
            }
            var points = new List<Point>();
            foreach (var item in list.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.Object
                    || Number(item, "lat", 90, -90) is not { } latitude || Number(item, "lon", 180, -180) is not { } longitude)
                {
                    return ([], $"Point {points.Count + 1}: \"lat\" and \"lon\" must be numbers, in degrees.");
                }
                var elevation = Number(item, "elevation", 9000, -500);
                if (elevation is null && item.TryGetProperty("elevation", out var given) && given.ValueKind != JsonValueKind.Null)
                {
                    return ([], $"Point {points.Count + 1}: \"elevation\" must be a number between -500 and 9000, in metres, or be left out.");
                }
                points.Add(new Point(latitude, longitude, elevation));
            }
            return (points, null);
        }
        // The second: a name or a text that is not valid Unicode
        catch (Exception e) when (e is JsonException or InvalidOperationException)
        {
            // Without the reason, which could quote the body
            return ([], "The body must be JSON.");
        }
    }

    private static double? Number(JsonElement item, string name, double max, double min) =>
        item.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number
        && value.TryGetDouble(out var number) && number >= min && number <= max ? number : null;

    private sealed record ConditionsAnswer(Attribution Source, bool CanReadStations, IReadOnlyList<PointConditions> Points);

    // For the description only
    private sealed record Question(IReadOnlyList<QuestionPoint> Points);

    private sealed record QuestionPoint(double Lat, double Lon, double? Elevation = null);
}

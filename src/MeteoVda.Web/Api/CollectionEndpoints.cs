using MeteoVda.Web.Collector;
using MeteoVda.Web.Data;
using Microsoft.AspNetCore.Mvc;

namespace MeteoVda.Web.Api;

/// <summary>When the stations are read, and reading them all now.</summary>
public static class CollectionEndpoints
{
    public static void MapCollection(this IEndpointRouteBuilder api)
    {
        api.MapGet("/collection", async ([FromServices] CollectionPlan? plan, [FromServices] Collection? collection, Archive archive, CancellationToken cancellationToken) =>
                Results.Ok(await StateAsync(plan, collection, archive, cancellationToken)))
            .WithSummary("When the stations are read next, and when a person can have them read")
            .WithDescription("""
                "enabled": false with the collection off, and then only "last_read_at" and "last_outcome" can be there. "next_at" is
                null while "running". From "can_start_at", which can be past, POST is accepted. "last_outcome": done; partial, some
                station could not be read, which is normal; refused, the source stopped it; failed; null, none or not ended.
                """)
            .Produces<CollectionState>();
        api.MapPost("/collection", StartAsync)
            .WithSummary("Reads all the stations from the source now, instead of at the next collection")
            .WithDescription("""
                At most once an hour from the start of the last, whoever asked, and not for half an hour after a refusal of the source.
                It answers at once: the reading takes some minutes, and the next automatic one is four hours after it. 202 also when
                it was already under way. The body is {}, as JSON: another website cannot send it.
                """)
            .Produces<CollectionState>(StatusCodes.Status202Accepted)
            .ProducesProblem(StatusCodes.Status415UnsupportedMediaType)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);
    }

    private static async Task<IResult> StartAsync(
        HttpRequest request, [FromServices] CollectionPlan? plan, [FromServices] Collection? collection, Archive archive, TimeProvider time, CancellationToken cancellationToken)
    {
        if (!request.HasJsonContentType())
        {
            return Results.Problem("The body must be JSON.", statusCode: StatusCodes.Status415UnsupportedMediaType);
        }
        if (plan is null || collection is null)
        {
            return Results.Problem("The collection is off.", statusCode: StatusCodes.Status503ServiceUnavailable);
        }
        if (plan.NextAt is not null)
        {
            if (await collection.CanStartAtAsync(cancellationToken) > time.GetUtcNow())
            {
                return Results.Problem("The stations were read, or the source refused, too short a time ago.", statusCode: StatusCodes.Status429TooManyRequests);
            }
            plan.Start();
        }
        return Results.Json(await StateAsync(plan, collection, archive, cancellationToken), statusCode: StatusCodes.Status202Accepted);
    }

    private static async Task<CollectionState> StateAsync(CollectionPlan? plan, Collection? collection, Archive archive, CancellationToken cancellationToken)
    {
        // Before the rest: a collection that ends meanwhile is seen as under way, and asked about again
        var nextAt = plan?.NextAt;
        return new(
            plan is not null,
            plan is not null && nextAt is null,
            nextAt,
            collection is null ? null : await collection.CanStartAtAsync(cancellationToken),
            await archive.LastReadAsync(cancellationToken),
            (await archive.LastRunAsync(cancellationToken))?.Outcome);
    }

    private sealed record CollectionState(
        bool Enabled, bool Running, DateTimeOffset? NextAt, DateTimeOffset? CanStartAt, DateTimeOffset? LastReadAt, string? LastOutcome);
}

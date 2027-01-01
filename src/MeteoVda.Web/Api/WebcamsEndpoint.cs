using MeteoVda.Web.Webcams;

namespace MeteoVda.Web.Api;

/// <summary>The webcams: where they are and where their photos are seen.</summary>
public static class WebcamsEndpoint
{
    private static readonly WebcamsAnswer Answer = new([.. WebcamList.All.OrderBy(w => w.Name, StringComparer.InvariantCulture)]);

    public static void MapWebcams(this IEndpointRouteBuilder api) =>
        api.MapGet("/webcams", () => Results.Ok(Answer))
            .WithSummary("The webcams of the region, by name")
            .WithDescription("""
                A list kept by hand, of webcams of others: the photos stay with their "source", to be named beside them with the
                link "page_url". Each has either "image_url", the last photo, or "embed_url", to be shown in an iframe. They are not
                live. The position and the elevation are null when they are not known for sure.
                """)
            .Produces<WebcamsAnswer>();

    private sealed record WebcamsAnswer(IReadOnlyList<Webcam> Webcams);
}

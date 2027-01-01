namespace MeteoVda.Web.Webcams;

/// <summary>A webcam of someone else: where it is, and where its photo is seen. Never the photo itself.</summary>
/// <param name="Id">It is in the addresses of the website: it does not change.</param>
/// <param name="Source">Who publishes it, to be named beside the photo.</param>
/// <param name="ImageUrl">The last photo, always at the same address; null when the source has no such address.</param>
/// <param name="EmbedUrl">What the source offers to show it in another site, in an iframe; null when there is the photo.</param>
/// <param name="Latitude">Null, with the longitude, when it is not known for sure.</param>
/// <param name="ElevationM">Null when the source does not say it.</param>
public sealed record Webcam(
    string Id, string Name, string Source, string PageUrl, string? ImageUrl, string? EmbedUrl,
    double? Latitude, double? Longitude, int? ElevationM);

namespace MeteoVda.Web.Api;

/// <summary>A body read by the endpoint itself: the framework would log what it cannot read.</summary>
public static class SmallBody
{
    private const int MaxBytes = 64 * 1024;

    /// <summary>Null when it is too large, declared or not.</summary>
    public static async Task<ReadOnlyMemory<byte>?> ReadAsync(HttpRequest request, CancellationToken cancellationToken)
    {
        if (request.ContentLength > MaxBytes)
        {
            return null;
        }
        var body = new byte[MaxBytes + 1];
        var read = await request.Body.ReadAtLeastAsync(body, body.Length, throwOnEndOfStream: false, cancellationToken);
        // Not "? null :", which here would be an empty body
        if (read > MaxBytes)
        {
            return null;
        }
        return body.AsMemory(0, read);
    }

    public static IResult TooLarge() =>
        Results.Problem("The body must be of 64 KB at most.", statusCode: StatusCodes.Status413PayloadTooLarge);
}

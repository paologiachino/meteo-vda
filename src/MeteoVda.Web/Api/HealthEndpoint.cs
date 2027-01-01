using System.Net.Sockets;
using MeteoVda.Web.Data;
using Npgsql;

namespace MeteoVda.Web.Api;

/// <summary>Whether the service can work: the database answers and has the tables this version expects.</summary>
public static partial class HealthEndpoint
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(3);

    public static void MapHealth(this IEndpointRouteBuilder api) => api.MapGet("/health", GetAsync)
        .WithSummary("Whether the service works, and when the source was last read")
        .Produces<HealthyService>()
        .Produces<Health>(StatusCodes.Status503ServiceUnavailable);

    private static async Task<IResult> GetAsync(NpgsqlDataSource database, Archive archive, ILogger<Migrator> logger, CancellationToken cancellationToken)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(Limit);
        try
        {
            // Npgsql does not give up a connection half opened when asked to: the wait stops here, whatever it does
            return await new Migrator(database, Migrator.Embedded).PendingAsync(limit.Token).WaitAsync(limit.Token) == 0
                // Old data are not a fault of the service: they are said, and the status stays
                ? Results.Ok(new HealthyService("ok", await archive.LastReadAsync(limit.Token).WaitAsync(limit.Token)))
                : Unavailable("migrations_pending");
        }
        // An unknown host is a SocketException of its own; the time limit, a cancellation
        catch (Exception e) when (e is NpgsqlException or SocketException or TimeoutException
            || (e is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            // The reason is for the logs: the answer says nothing about the connection
            LogUnavailable(logger, e.Message);
            return Unavailable("database_unavailable");
        }
    }

    private static IResult Unavailable(string status) =>
        Results.Json(new Health(status), statusCode: StatusCodes.Status503ServiceUnavailable);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The database does not answer: {Reason}")]
    private static partial void LogUnavailable(ILogger logger, string reason);

    private sealed record Health(string Status);

    private sealed record HealthyService(string Status, DateTimeOffset? LastReadAt);
}

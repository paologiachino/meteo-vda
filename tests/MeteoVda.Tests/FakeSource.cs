using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace MeteoVda.Tests;

/// <summary>The recorded answers of the source (Recorded/README.md).</summary>
public static class Recorded
{
    public const string Token = "0123456789abcdef0123456789abcdef01234567"; // made up

    public static string Read(string name) => File.ReadAllText(Path.Combine(Folder(), name));

    private static string Folder([CallerFilePath] string thisFile = "") => Path.Combine(Path.GetDirectoryName(thisFile)!, "Recorded");
}

public sealed record SourceRequest(string Method, string Path, IReadOnlyDictionary<string, string> Form, DateTimeOffset At, string UserAgent);

/// <summary>
/// A site on this machine that answers as the region's does: every page opens a
/// session with a token and a cookie of its own, and values are given only to
/// who sends both.
/// </summary>
public sealed class FakeSource : IAsyncDisposable
{
    private readonly WebApplication _app;
    private readonly ConcurrentDictionary<string, string> _sessions = new(); // cookie, token
    private readonly ConcurrentQueue<SourceRequest> _requests = new();

    private FakeSource(TimeProvider time)
    {
        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        _app = builder.Build();
        _app.Urls.Add("http://127.0.0.1:0");
        _app.Run(async context =>
        {
            var form = context.Request.HasFormContentType
                ? (await context.Request.ReadFormAsync()).ToDictionary(f => f.Key, f => f.Value.ToString())
                : [];
            var request = new SourceRequest(context.Request.Method, context.Request.Path, form, time.GetUtcNow(), context.Request.Headers.UserAgent.ToString());
            _requests.Enqueue(request);
            await (Instead?.Invoke(request) ?? Answer(context, request)).ExecuteAsync(context);
        });
    }

    public Uri Address => new(_app.Urls.First());

    public IReadOnlyList<SourceRequest> Requests => [.. _requests];

    /// <summary>The tokens given out, which must appear nowhere.</summary>
    public IEnumerable<string> Tokens => _sessions.Values;

    /// <summary>What to answer in place of the usual, or null.</summary>
    public Func<SourceRequest, IResult?>? Instead { get; set; }

    /// <summary>The values of a station: by default three days of station 1340.</summary>
    public Func<SourceRequest, string> Values { get; set; } = _ => Recorded.Read("values-1340-3-days.json");

    public static IResult Refusal => Results.Text(Recorded.Read("refused.json"), "application/json");

    public static async Task<FakeSource> StartAsync(TimeProvider time)
    {
        var source = new FakeSource(time);
        await source._app.StartAsync(TestContext.Current.CancellationToken);
        return source;
    }

    /// <summary>The sessions opened so far are not recognized any more.</summary>
    public void ForgetSessions()
    {
        foreach (var cookie in _sessions.Keys)
        {
            _sessions[cookie] = "expired";
        }
    }

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    private IResult Answer(HttpContext context, SourceRequest request)
    {
        if (request is { Method: "GET", Path: "/str_dataview" })
        {
            return Page(context, "stations.html");
        }
        if (request.Method == "GET" && request.Path.StartsWith("/str_dataview_station/", StringComparison.Ordinal))
        {
            return Page(context, "station-1000.html");
        }
        if (request is { Method: "POST", Path: "/str_dataview_get_allparams_data" })
        {
            var known = _sessions.TryGetValue(context.Request.Cookies["session"] ?? "", out var token)
                && context.Request.Headers["X-CSRF-Token"] == token
                && context.Request.Headers.XRequestedWith == "XMLHttpRequest";
            return known ? Results.Text(Values(request), "application/json") : Refusal;
        }
        return Results.NotFound();
    }

    private IResult Page(HttpContext context, string name)
    {
        var (cookie, token) = (Guid.NewGuid().ToString("N"), Guid.NewGuid().ToString("N") + "01234567");
        _sessions[cookie] = token;
        context.Response.Cookies.Append("session", cookie);
        return Results.Text(Recorded.Read(name).Replace(Recorded.Token, token, StringComparison.Ordinal), "text/html");
    }
}

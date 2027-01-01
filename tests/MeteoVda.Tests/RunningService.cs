using MeteoVda.Web;
using Microsoft.AspNetCore.Builder;

namespace MeteoVda.Tests;

/// <summary>The service as it runs, on a free port of this machine.</summary>
public sealed class RunningService : IAsyncDisposable
{
    private readonly WebApplication _app;

    private RunningService(WebApplication app)
    {
        _app = app;
        Client = new HttpClient { BaseAddress = new Uri(app.Urls.First()) };
    }

    public HttpClient Client { get; }

    public static async Task<RunningService> StartAsync(Settings settings, Action<WebApplicationBuilder>? configure = null, string? pages = null)
    {
        var app = Service.Create(["--urls", "http://127.0.0.1:0", .. pages is null ? [] : (string[])["--webroot", pages]], settings, configure);
        await app.StartAsync(TestContext.Current.CancellationToken);
        return new RunningService(app);
    }

    public async ValueTask DisposeAsync()
    {
        Client.Dispose();
        await _app.DisposeAsync();
    }
}

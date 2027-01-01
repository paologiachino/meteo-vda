using System.Net;
using System.Text.Json;
using MeteoVda.Web.Data;
using MeteoVda.Web.Source;
using Microsoft.AspNetCore.Builder;

namespace MeteoVda.Tests;

/// <summary>The service with an archive of its own, filled as the collector would.</summary>
public sealed class ApiSetup : IAsyncDisposable
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public required TestDatabase Database { get; init; }

    public required RunningService Service { get; init; }

    public Archive Archive => new(Database.App);

    public static async Task<ApiSetup> StartAsync(Action<WebApplicationBuilder>? configure = null)
    {
        var database = await TestDatabase.CreateAsync(migrated: true);
        return new ApiSetup { Database = database, Service = await RunningService.StartAsync(database.Settings, configure) };
    }

    /// <summary>One value an hour from that instant; null, a missing one.</summary>
    public Task SaveAsync(int station, Parameter parameter, string from, params double?[] values)
    {
        var start = DateTimeOffset.Parse(from, null);
        return Archive.SaveReadingsAsync(station, [.. values.Select((v, i) => new Reading(parameter, start.AddHours(i), v))], start, Cancellation);
    }

    public async Task<(HttpStatusCode Status, string Body)> GetAsync(string path)
    {
        using var response = await Service.Client.GetAsync(new Uri(path, UriKind.Relative), Cancellation);
        return (response.StatusCode, await response.Content.ReadAsStringAsync(Cancellation));
    }

    public async Task<JsonElement> JsonAsync(string path)
    {
        var (status, body) = await GetAsync(path);
        Assert.True(status == HttpStatusCode.OK, $"{status} {body}");
        return JsonElement.Parse(body);
    }

    public async ValueTask DisposeAsync()
    {
        await Service.DisposeAsync();
        await Database.DisposeAsync();
    }
}

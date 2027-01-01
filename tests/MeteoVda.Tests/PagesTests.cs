using System.Net;
using MeteoVda.Web;

namespace MeteoVda.Tests;

/// <summary>The website's files, served beside the API. No database: these addresses do not need one.</summary>
public sealed class PagesTests : IDisposable
{
    private const string Page = "<!doctype html><title>Meteo VdA</title>";

    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("meteo-vda-pages");

    public PagesTests()
    {
        File.WriteAllText(Path.Combine(_folder.FullName, "index.html"), Page);
        File.WriteAllText(Path.Combine(_folder.FullName, "main-ABCD2345.js"), "// code");
        File.WriteAllText(Path.Combine(_folder.FullName, "favicon.svg"), "<svg/>");
    }

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public void Dispose() => _folder.Delete(recursive: true);

    [Theory]
    [InlineData("/")]
    [InlineData("/index.html")]
    [InlineData("/neve")]
    [InlineData("/stazioni/1600?periodo=7d")]
    [InlineData("/apicoltura")]
    public async Task The_page_answers_its_addresses(string path)
    {
        await using var service = await StartAsync(_folder.FullName);

        using var response = await GetAsync(service, path);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/html", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(Page, await response.Content.ReadAsStringAsync(Cancellation));
        Assert.Equal("no-cache", response.Headers.CacheControl?.ToString());
    }

    [Fact]
    public async Task Only_files_with_a_hash_are_kept()
    {
        await using var service = await StartAsync(_folder.FullName);

        using var hashed = await GetAsync(service, "/main-ABCD2345.js");
        using var plain = await GetAsync(service, "/favicon.svg");
        using var missing = await GetAsync(service, "/main-ZZZZ2345.js");

        Assert.Equal("public, max-age=31536000, immutable", Assert.Single(hashed.Headers.GetValues("Cache-Control")));
        Assert.Equal("no-cache", plain.Headers.CacheControl?.ToString());
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    [Theory]
    [InlineData("/api")]
    [InlineData("/api/nothing")]
    [InlineData("/api/v1/nothing")]
    [InlineData("/API/v1/nothing")]
    public async Task The_api_stays_the_api(string path)
    {
        await using var service = await StartAsync(_folder.FullName);

        using var response = await GetAsync(service, path);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.NotEqual("text/html", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Other_methods_are_not_pages()
    {
        await using var service = await StartAsync(_folder.FullName);

        using var page = await service.Client.PostAsync(new Uri("/neve", UriKind.Relative), null, Cancellation);
        using var api = await GetAsync(service, "/api/v1/conditions");

        Assert.Equal(HttpStatusCode.NotFound, page.StatusCode);
        Assert.Equal(HttpStatusCode.MethodNotAllowed, api.StatusCode);
    }

    [Fact]
    public async Task Without_pages_the_service_works()
    {
        await using var service = await StartAsync(Path.Combine(_folder.FullName, "none"));

        using var page = await GetAsync(service, "/");
        using var api = await GetAsync(service, "/api/v1/nothing");

        Assert.Equal(HttpStatusCode.NotFound, page.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, api.StatusCode);
    }

    [Fact]
    public async Task Pages_are_not_counted_in_the_limit()
    {
        await using var service = await StartAsync(_folder.FullName);

        for (var i = 0; i < 1201; i++)
        {
            using var response = await GetAsync(service, "/");
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }
    }

    private static Task<HttpResponseMessage> GetAsync(RunningService service, string path) =>
        service.Client.GetAsync(new Uri(path, UriKind.Relative), Cancellation);

    private static Task<RunningService> StartAsync(string pages) =>
        RunningService.StartAsync(new Settings("Host=127.0.0.1;Port=1;Database=d;Username=someone;Password=x", null), pages: pages);
}

using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using MeteoVda.Web;
using Microsoft.AspNetCore.Routing;

namespace MeteoVda.Tests;

/// <summary>The Bruno collection (bruno/) has one request per endpoint, no more, no less.</summary>
public sealed partial class BrunoCollectionTests
{
    [Fact]
    public async Task Every_endpoint_has_a_bruno_request_and_nothing_else()
    {
        await using var app = Service.Create([], new Settings("Host=unused", null));
        var endpoints = ((IEndpointRouteBuilder)app).DataSources
            .SelectMany(s => s.Endpoints).OfType<RouteEndpoint>()
            .SelectMany(e => e.Metadata.GetRequiredMetadata<HttpMethodMetadata>().HttpMethods
                .Select(method => $"{method} {Normalize("/" + e.RoutePattern.RawText!.TrimStart('/'))}"))
            .Order().ToArray();

        Assert.NotEmpty(endpoints);
        Assert.Equal(endpoints, BrunoRequests().Order());
    }

    private static IEnumerable<string> BrunoRequests([CallerFilePath] string thisFile = "")
    {
        var folder = Path.Combine(Path.GetDirectoryName(thisFile)!, "..", "..", "bruno");
        foreach (var file in Directory.EnumerateFiles(folder, "*.yml", SearchOption.AllDirectories))
        {
            var text = File.ReadAllText(file);
            var (method, url) = (MethodLine().Match(text), UrlLine().Match(text));
            if (method.Success && url.Success) // not the collection, folder and environment files
            {
                var path = url.Groups[1].Value.Replace("{{baseUrl}}", "", StringComparison.Ordinal).Split('?')[0];
                yield return $"{method.Groups[1].Value.ToUpperInvariant()} {Normalize(path)}";
            }
        }
    }

    /// <summary>Route parameters, {id} or :id, all become {}.</summary>
    private static string Normalize(string path) => Parameter().Replace(path.TrimEnd('/'), "{}");

    [GeneratedRegex(@"^\s+method:\s*(\w+)\s*$", RegexOptions.Multiline)]
    private static partial Regex MethodLine();

    [GeneratedRegex(@"^\s+url:\s*""?([^""\n]+)""?\s*$", RegexOptions.Multiline)]
    private static partial Regex UrlLine();

    [GeneratedRegex(@"\{[^}]+\}|:[A-Za-z_]+")]
    private static partial Regex Parameter();
}

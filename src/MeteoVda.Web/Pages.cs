using System.Text.RegularExpressions;

namespace MeteoVda.Web;

/// <summary>
/// The website: the files of "wwwroot", which the image has and development does not.
/// Its addresses exist in the browser only: whoever opens one gets index.html.
/// </summary>
public static partial class Pages
{
    private const string Index = "/index.html";

    public static void UsePages(this WebApplication app)
    {
        app.Use((context, next) =>
        {
            if (IsPage(context))
            {
                context.Request.Path = Index;
            }
            return next(context);
        });
        app.UseStaticFiles(new StaticFileOptions
        {
            // index.html names the files of its release, so it is asked for every time; they never change
            OnPrepareResponse = file => file.Context.Response.Headers.CacheControl =
                Hashed().IsMatch(file.File.Name) ? "public, max-age=31536000, immutable" : "no-cache",
        });
    }

    /// <summary>Not an address of the API, right or wrong, nor a file: a missing script must not be a page.</summary>
    private static bool IsPage(HttpContext context) =>
        context.GetEndpoint() is null
        && (HttpMethods.IsGet(context.Request.Method) || HttpMethods.IsHead(context.Request.Method))
        && !context.Request.Path.StartsWithSegments("/api", StringComparison.OrdinalIgnoreCase)
        && !Path.HasExtension(context.Request.Path.Value);

    /// <summary>As Angular's build names them: main-ABCD2345.js.</summary>
    [GeneratedRegex(@"-[A-Z0-9]{8}\.[a-z0-9]+\z")]
    private static partial Regex Hashed();
}

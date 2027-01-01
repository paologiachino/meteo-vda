using System.Globalization;
using System.Text.RegularExpressions;

namespace MeteoVda.Web.Api;

/// <summary>The period of a question: "from" included, "to" excluded.</summary>
public static partial class Period
{
    private static readonly TimeSpan Longest = TimeSpan.FromDays(366);

    /// <summary>The two instants, or what is wrong with them.</summary>
    public static (DateTimeOffset From, DateTimeOffset To, string? Problem) Read(string? from, string? to)
    {
        if (Instant(from) is not { } start)
        {
            return Wrong("\"from\" must be an instant with its offset, like 2026-12-24T00:00:00Z. In an address, + is written %2B.");
        }
        if (Instant(to) is not { } end)
        {
            return Wrong("\"to\" must be an instant with its offset, like 2026-12-25T00:00:00Z. In an address, + is written %2B.");
        }
        if (start >= end)
        {
            return Wrong("\"from\" must be before \"to\".");
        }
        return end - start > Longest ? Wrong("The interval must be of 366 days at most.") : (start, end, null);

        static (DateTimeOffset, DateTimeOffset, string?) Wrong(string problem) => (default, default, problem);
    }

    /// <summary>Null without an offset: nobody could tell which hour it is.</summary>
    private static DateTimeOffset? Instant(string? text) =>
        InstantWithOffset().IsMatch(text ?? "") && DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, out var instant) ? instant : null;

    [GeneratedRegex(@"^[0-9]{4}-[0-9]{2}-[0-9]{2}T[0-9]{2}:[0-9]{2}(:[0-9]{2}(\.[0-9]{1,7})?)?(Z|[+-][0-9]{2}:[0-9]{2})\z")]
    private static partial Regex InstantWithOffset();
}

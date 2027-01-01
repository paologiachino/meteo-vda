using System.Globalization;

namespace MeteoVda.Web.Source;

/// <summary>
/// Asks the region's site, politely: one request at a time, five seconds after
/// the end of the one before, whoever asks. A refusal is tried again once, with a
/// new session; the second is final, and it is up to the caller to stop.
/// It has no log: a token could end up there.
/// </summary>
public sealed class SourceClient(Uri baseAddress, TimeProvider time, TimeSpan? timeout = null) : IDisposable
{
    private const string ListPath = "/str_dataview";
    private const int MaxAnswerBytes = 10 * 1024 * 1024;

    private static readonly TimeSpan Pause = TimeSpan.FromSeconds(5);

    private readonly SemaphoreSlim _turn = new(1);
    private HttpClient? _session;
    private string? _token;
    private long? _lastEnd;

    public Task<IReadOnlyList<ListedStation>> StationsAsync(CancellationToken cancellationToken) =>
        InTurnAsync(async () => SourcePages.Stations(await PageAsync(ListPath, cancellationToken)), cancellationToken);

    public Task<StationDetails> DetailsAsync(int id, CancellationToken cancellationToken) =>
        InTurnAsync(async () => SourcePages.Details(await PageAsync($"{ListPath}_station/{Text(id)}", cancellationToken)), cancellationToken);

    /// <summary>The hourly values of a station, both ends included.</summary>
    public Task<IReadOnlyList<Reading>> HourlyAsync(int id, DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken) =>
        InTurnAsync(async () =>
        {
            if (_token is null)
            {
                await PageAsync(ListPath, cancellationToken);
            }
            using var request = new HttpRequestMessage(HttpMethod.Post, $"{ListPath}_get_allparams_data")
            {
                Headers = { { "X-CSRF-Token", _token }, { "X-Requested-With", "XMLHttpRequest" } },
                Content = new FormUrlEncodedContent(new Dictionary<string, string>
                {
                    ["id"] = Text(id),
                    ["aggr"] = "hh",
                    ["from"] = Instant(from),
                    ["to"] = Instant(to),
                }),
            };
            return SourceValues.Parse(await SendAsync(request, cancellationToken));
        }, cancellationToken);

    public void Dispose()
    {
        CloseSession();
        _turn.Dispose();
    }

    private async Task<T> InTurnAsync<T>(Func<Task<T>> ask, CancellationToken cancellationToken)
    {
        await _turn.WaitAsync(cancellationToken);
        try
        {
            try
            {
                return await ask();
            }
            catch (SourceRefusedException)
            {
                CloseSession();
                return await ask();
            }
        }
        catch (SourceRefusedException)
        {
            // The next question, whenever it comes, starts afresh
            CloseSession();
            throw;
        }
        finally
        {
            _turn.Release();
        }
    }

    /// <summary>A page, whose token becomes the session's.</summary>
    private async Task<string> PageAsync(string path, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        var html = await SendAsync(request, cancellationToken);
        _token = SourcePages.Token(html) ?? throw new SourceRefusedException("The source answered with a page that has no session");
        return html;
    }

    private async Task<string> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (_lastEnd is { } end && Pause - time.GetElapsedTime(end) is var left && left > TimeSpan.Zero)
        {
            await Task.Delay(left, time, cancellationToken);
        }
        _session ??= OpenSession();
        try
        {
            using var response = await _session.SendAsync(request, cancellationToken);
            return response.IsSuccessStatusCode
                ? await response.Content.ReadAsStringAsync(cancellationToken)
                : throw new SourceRefusedException($"The source answered with status {(int)response.StatusCode}");
        }
        catch (HttpRequestException e)
        {
            // Also an answer over the size limit
            throw new SourceRefusedException($"The source did not answer: {e.HttpRequestError}");
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new SourceRefusedException("The source did not answer in time");
        }
        finally
        {
            _lastEnd = time.GetTimestamp();
        }
    }

    private HttpClient OpenSession()
    {
        // No redirects: the site's own pages have none, and a login page elsewhere is a refusal
        var client = new HttpClient(new SocketsHttpHandler { UseCookies = true, AllowAutoRedirect = false })
        {
            BaseAddress = baseAddress,
            Timeout = timeout ?? TimeSpan.FromSeconds(60),
            MaxResponseContentBufferSize = MaxAnswerBytes,
        };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("weather-station-archive/1.0");
        return client;
    }

    private void CloseSession()
    {
        _session?.Dispose();
        _session = null;
        _token = null;
    }

    private static string Text(int id) => id.ToString(CultureInfo.InvariantCulture);

    private static string Instant(DateTimeOffset at) => at.UtcDateTime.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
}

using MeteoVda.Web.Source;
using Microsoft.AspNetCore.Http;

namespace MeteoVda.Tests;

public sealed class SourceClientTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 24, 14, 56, 0, TimeSpan.Zero);

    private readonly JumpingClock _clock = new(Now);

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_session_is_opened_once()
    {
        await using var source = await FakeSource.StartAsync(_clock);
        using var client = new SourceClient(source.Address, _clock);

        Assert.Equal(5, (await client.StationsAsync(Cancellation)).Count);
        Assert.Equal(6 * 73, (await HourlyAsync(client)).Count);
        Assert.Equal(1238, (await client.DetailsAsync(1000, Cancellation)).ElevationMeters);
        await HourlyAsync(client);

        Assert.Equal(["/str_dataview", "/str_dataview_get_allparams_data", "/str_dataview_station/1000", "/str_dataview_get_allparams_data"],
            source.Requests.Select(r => r.Path));
        Assert.All(source.Requests, r => Assert.Equal("weather-station-archive/1.0", r.UserAgent));
    }

    [Fact]
    public async Task Values_are_asked_in_utc_and_open_a_session_when_there_is_none()
    {
        await using var source = await FakeSource.StartAsync(_clock);
        using var client = new SourceClient(source.Address, _clock);

        await client.HourlyAsync(1340, new(2026, 12, 21, 1, 30, 0, TimeSpan.FromHours(1)), Now, Cancellation);

        Assert.Equal(2, source.Requests.Count);
        Assert.Equal(new Dictionary<string, string>
        {
            ["id"] = "1340",
            ["aggr"] = "hh",
            ["from"] = "2026-12-21 00:30:00",
            ["to"] = "2026-12-24 14:56:00",
        }, source.Requests[1].Form);
    }

    [Fact]
    public async Task Requests_are_five_seconds_apart_even_for_two_callers_at_once()
    {
        await using var source = await FakeSource.StartAsync(_clock);
        // A slow answer: the pause starts at its end
        source.Instead = _ =>
        {
            _clock.Advance(TimeSpan.FromSeconds(3));
            return null;
        };
        using var client = new SourceClient(source.Address, _clock);

        await Task.WhenAll(HourlyAsync(client), HourlyAsync(client), client.DetailsAsync(1000, Cancellation));

        Assert.Equal(4, source.Requests.Count);
        Assert.Equal([0, 8, 16, 24], source.Requests.Select(r => (r.At - Now).TotalSeconds));
    }

    [Fact]
    public async Task No_pause_is_made_when_enough_time_has_passed()
    {
        await using var source = await FakeSource.StartAsync(_clock);
        using var client = new SourceClient(source.Address, _clock);

        await client.StationsAsync(Cancellation);
        _clock.Advance(TimeSpan.FromHours(1));
        await client.StationsAsync(Cancellation);

        Assert.Equal(TimeSpan.FromHours(1), source.Requests[1].At - source.Requests[0].At);
    }

    [Fact]
    public async Task An_expired_session_is_opened_again()
    {
        await using var source = await FakeSource.StartAsync(_clock);
        using var client = new SourceClient(source.Address, _clock);
        await HourlyAsync(client);
        source.ForgetSessions();

        Assert.NotEmpty(await HourlyAsync(client));

        Assert.Equal(["GET", "POST", "POST", "GET", "POST"], source.Requests.Select(r => r.Method));
    }

    [Fact]
    public async Task A_second_refusal_is_final()
    {
        await using var source = await FakeSource.StartAsync(_clock);
        source.Instead = r => r.Method == "POST" ? FakeSource.Refusal : null;
        using var client = new SourceClient(source.Address, _clock);

        await Assert.ThrowsAsync<SourceRefusedException>(() => HourlyAsync(client));

        Assert.Equal(["GET", "POST", "GET", "POST"], source.Requests.Select(r => r.Method));
    }

    [Theory]
    [InlineData("html")]
    [InlineData("500")]
    [InlineData("429")]
    [InlineData("redirect")]
    [InlineData("large")]
    [InlineData("slow")]
    public async Task What_is_not_an_answer_is_a_refusal(string kind)
    {
        await using var source = await FakeSource.StartAsync(_clock);
        using var client = new SourceClient(source.Address, _clock, TimeSpan.FromSeconds(kind == "slow" ? 0.5 : 20));
        await client.StationsAsync(Cancellation);
        source.Instead = _ => kind switch
        {
            "html" => Results.Text("<html><body>Login</body></html>", "text/html"),
            "redirect" => Results.Redirect("http://127.0.0.1:1/elsewhere"),
            "large" => Results.Text(new string(' ', 10 * 1024 * 1024 + 1)),
            "slow" => new Slow(),
            _ => Results.StatusCode(int.Parse(kind, null)),
        };

        await Assert.ThrowsAsync<SourceRefusedException>(() => client.StationsAsync(Cancellation));
        await Assert.ThrowsAsync<SourceRefusedException>(() => client.DetailsAsync(1000, Cancellation));
        await Assert.ThrowsAsync<SourceRefusedException>(() => HourlyAsync(client));

        Assert.InRange(source.Requests.Count, 1 + 6, 1 + 7); // each question twice at most, with its session
    }

    [Fact]
    public async Task A_site_that_is_down_is_a_refusal()
    {
        using var client = new SourceClient(new Uri("http://127.0.0.1:1"), _clock);

        await Assert.ThrowsAsync<SourceRefusedException>(() => client.StationsAsync(Cancellation));
    }

    [Fact]
    public async Task An_answer_in_another_form_is_not_asked_again()
    {
        await using var source = await FakeSource.StartAsync(_clock);
        source.Values = _ => """{"res":"OK","data":[{"parameter_id":1}]}""";
        using var client = new SourceClient(source.Address, _clock);

        await Assert.ThrowsAsync<SourceFormatException>(() => HourlyAsync(client));

        Assert.Equal(2, source.Requests.Count);
    }

    [Fact]
    public async Task Whoever_stops_waiting_is_not_refused()
    {
        await using var source = await FakeSource.StartAsync(_clock);
        source.Instead = _ => new Slow();
        using var client = new SourceClient(source.Address, _clock);
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(Cancellation);
        stop.CancelAfter(TimeSpan.FromMilliseconds(300));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => client.StationsAsync(stop.Token));

        // and the client is still good
        source.Instead = null;
        Assert.Equal(5, (await client.StationsAsync(Cancellation)).Count);
    }

    [Fact]
    public async Task The_token_is_not_in_the_exceptions()
    {
        await using var source = await FakeSource.StartAsync(_clock);
        // The refusal repeats what it was sent
        source.Instead = r => r.Method == "POST" ? Results.Text($$"""{"res":"ERROR {{string.Join(' ', source.Tokens)}}"}""") : null;
        using var client = new SourceClient(source.Address, _clock);

        var refused = await Assert.ThrowsAsync<SourceRefusedException>(() => HourlyAsync(client));

        Assert.NotEmpty(source.Tokens);
        Assert.All(source.Tokens, token => Assert.DoesNotContain(token, refused.ToString(), StringComparison.Ordinal));
    }

    private static Task<IReadOnlyList<Reading>> HourlyAsync(SourceClient client) =>
        client.HourlyAsync(1340, Now.AddDays(-3), Now, Cancellation);

    private sealed class Slow : IResult
    {
        public async Task ExecuteAsync(HttpContext httpContext)
        {
            try
            {
                await Task.Delay(TimeSpan.FromSeconds(30), httpContext.RequestAborted);
            }
            catch (OperationCanceledException)
            {
                // The client has gone, as expected
            }
        }
    }
}

using MeteoVda.Web.Data;
using MeteoVda.Web.Events;
using MeteoVda.Web.Source;

namespace MeteoVda.Tests.Events;

/// <summary>Stations at 600 m, unless said. July asks for 32 °C there, June for 31, October for 24.</summary>
public sealed class HeatRuleTests
{
    [Fact]
    public void Three_hot_days_at_three_stations()
    {
        var found = Assert.Single(Events(Station(1, 600, "2026-07-10", 32, 33.5, 32), Station(2, 600, "2026-07-10", 32, 32, 32), Station(3, 600, "2026-07-10", 35, 34, 33)));

        Assert.Equal((EventType.Heat, ElevationBand.Low, true, false), (found.Type, found.Band, found.Confirmed, found.WithFoehn));
        Assert.Equal((Instant("2026-07-09T22:00Z"), Instant("2026-07-12T22:00Z")), (found.Start, found.End));
        Assert.Equal([3, 1, 2], found.Stations.Select(s => s.Station.Id)); // the hottest first
        Assert.Equal([new Amount("highest_temperature", "°C", 33.5, Instant("2026-07-11T12:00Z"))], found.Stations[1].Spell.Amounts);
    }

    [Fact]
    public void Less_than_that_is_not_an_event()
    {
        Assert.Empty(Events([.. Alike(3, 32, 32)])); // two days
        Assert.Empty(Events([.. Alike(2, 32, 32, 32)])); // two stations
        Assert.Empty(Events([.. Alike(3, 32, 31.9, 32)]));
        Assert.Empty(Events());
    }

    [Fact]
    public void Not_always_the_same_stations()
    {
        var found = Assert.Single(Events(
            Station(1, 600, "2026-07-10", 32, 20, 33), Station(2, 600, "2026-07-10", 32, 32, 20),
            Station(3, 600, "2026-07-10", 32, 32, 32), Station(4, 600, "2026-07-10", 20, 32, 32)));

        Assert.Equal([1, 2, 3, 4], found.Stations.Select(s => s.Station.Id));
        // Each with its own hot days
        Assert.Equal((Instant("2026-07-09T22:00Z"), Instant("2026-07-11T22:00Z")), (found.Stations[1].Spell.Start, found.Stations[1].Spell.End));
        Assert.Equal((Instant("2026-07-10T22:00Z"), Instant("2026-07-12T22:00Z")), (found.Stations[3].Spell.Start, found.Stations[3].Spell.End));
    }

    [Theory]
    [InlineData(31, 0)]
    [InlineData(32, 1)]
    public void Each_day_has_the_threshold_of_its_month(double firstOfJuly, int events) =>
        Assert.Equal(events, Events([.. Enumerable.Range(1, 3).Select(id => Station(id, 600, "2026-06-29", 31, 31, firstOfJuly))]).Count);

    [Theory]
    [InlineData(999, 32, ElevationBand.Low)]
    [InlineData(1000, 27, ElevationBand.Middle)]
    [InlineData(2000, 27, ElevationBand.Middle)]
    [InlineData(2001, 20, ElevationBand.High)]
    public void The_band_is_that_of_the_pages(double elevation, double celsius, ElevationBand band)
    {
        Assert.Equal(band, Assert.Single(Events([.. Enumerable.Range(1, 3).Select(id => Station(id, elevation, "2026-07-10", celsius, celsius, celsius))])).Band);
        Assert.Empty(Events([.. Enumerable.Range(1, 3).Select(id => Station(id, elevation, "2026-07-10", celsius - 0.1, celsius - 0.1, celsius - 0.1))]));
    }

    [Fact]
    public void Without_an_elevation_a_station_does_not_count() =>
        Assert.Empty(Events(Station(1, 600, "2026-07-10", 40, 40, 40), Station(2, 600, "2026-07-10", 40, 40, 40), Station(3, null, "2026-07-10", 40, 40, 40)));

    [Fact]
    public void Each_band_has_its_event() =>
        Assert.Equal([ElevationBand.Low, ElevationBand.High], Events(
            [.. Alike(3, 32, 32, 32), .. Enumerable.Range(4, 3).Select(id => Station(id, 2500, "2026-07-10", 20, 20, 20))]).Select(e => e.Band!.Value));

    [Fact]
    public void The_day_is_of_the_place()
    {
        // Midnight in Rome: 22:00 UTC of the day before
        var found = Assert.Single(Events([.. Enumerable.Range(1, 3).Select(id => new StationSeries(Place(id, 600), Series(
            (Instant("2026-07-09T22:00Z"), 32), (Instant("2026-07-11T12:00Z"), 32), (Instant("2026-07-12T21:00Z"), 32))))]));

        Assert.Equal((Instant("2026-07-09T22:00Z"), Instant("2026-07-12T22:00Z")), (found.Start, found.End));
    }

    [Fact]
    public void The_day_the_clocks_change_is_longer()
    {
        var found = Assert.Single(Events([.. Enumerable.Range(1, 3).Select(id => Station(id, 600, "2026-10-23", 24, 24, 24))]));

        Assert.Equal((Instant("2026-10-22T22:00Z"), Instant("2026-10-25T23:00Z")), (found.Start, found.End));
    }

    private static IReadOnlyList<NaturalEvent> Events(params StationSeries[] stations) => HeatRule.Events(stations, EventThresholds.Initial);

    private static IEnumerable<StationSeries> Alike(int stations, params double[] highs) =>
        Enumerable.Range(1, stations).Select(id => Station(id, 600, "2026-07-10", highs));

    /// <summary>The highest of each day from that one, at noon UTC, and 5 °C at six.</summary>
    private static StationSeries Station(int id, double? elevation, string from, params double[] highs) => new(
        Place(id, elevation),
        Series([.. highs.SelectMany((high, day) => ((DateTimeOffset, double)[])[(Instant(from + "T06:00Z").AddDays(day), 5), (Instant(from + "T12:00Z").AddDays(day), high)])]));

    private static StationPlace Place(int id, double? elevation) => new(id, $"S{id}", 45.7, 7.3, elevation);

    private static Dictionary<Parameter, HourGrid> Series(params (DateTimeOffset At, double Celsius)[] hours) =>
        new() { [Parameter.Temperature] = HourGrid.Of([.. hours.Select(h => new HourValue(h.At, (float)h.Celsius))]) };

    private static DateTimeOffset Instant(string text) => DateTimeOffset.Parse(text, null);
}

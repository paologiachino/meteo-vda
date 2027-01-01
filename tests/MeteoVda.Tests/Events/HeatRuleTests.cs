using MeteoVda.Web.Data;
using MeteoVda.Web.Events;
using MeteoVda.Web.Source;

namespace MeteoVda.Tests.Events;

/// <summary>Three days of July 2026, compared with the same days of 2024 and 2025, unless said.</summary>
public sealed class HeatRuleTests
{
    private static readonly int[] TwoYearsBefore = [2024, 2025];

    [Fact]
    public void Three_hot_days_at_three_stations()
    {
        var found = Assert.Single(Events(Station(1, 32, 33.5, 32), Station(2, 32, 32, 32), Station(3, 35, 34, 33)));

        Assert.Equal((EventType.Heat, true, false), (found.Type, found.Confirmed, found.WithFoehn));
        Assert.Equal((Instant("2026-07-09T22:00Z"), Instant("2026-07-12T22:00Z")), (found.Start, found.End));
        Assert.Equal([3, 1, 2], found.Stations.Select(s => s.Station.Id)); // the most over its normal first
        var at = Instant("2026-07-11T12:00Z");
        Assert.Equal([new Amount("above_normal", "°C", 8.5, at), new Amount("highest_temperature", "°C", 33.5, at)], found.Stations[1].Spell.Amounts);
    }

    [Fact]
    public void Less_than_that_is_not_an_event()
    {
        Assert.Empty(Events(Alike(3, 32, 32))); // two days
        Assert.Empty(Events(Alike(2, 32, 32, 32))); // two stations
        Assert.Empty(Events(Alike(3, 32, 25, 32))); // a day as the others
        Assert.Empty(Events());
    }

    [Fact]
    public void Each_station_has_its_own_normal_and_the_event_is_one()
    {
        // 12 °C is a lot at the third, and 30 nothing strange at the fourth
        var found = Assert.Single(Events(
            Station(1, 32, 32, 32), Station(2, 32, 32, 32),
            Of(3, 2500, [.. Days("2026-07-10", 12, 12, 12), .. Around(TwoYearsBefore, 4)]),
            Of(4, 400, [.. Days("2026-07-10", 30, 30, 30), .. Around(TwoYearsBefore, 30)])));

        Assert.Equal([3, 1, 2], found.Stations.Select(s => s.Station.Id));
        Assert.Equal([8, 7, 7], found.Stations.Select(s => s.Spell.Amounts[0].Value));
    }

    [Fact]
    public void Not_always_the_same_stations()
    {
        var found = Assert.Single(Events(Station(1, 32, 20, 33), Station(2, 32, 32, 20), Station(3, 32, 32, 32), Station(4, 20, 32, 32)));

        Assert.Equal([1, 2, 3, 4], found.Stations.Select(s => s.Station.Id).Order());
        // Each with its own hot days
        var (second, fourth) = (found.Stations.Single(s => s.Station.Id == 2).Spell, found.Stations.Single(s => s.Station.Id == 4).Spell);
        Assert.Equal((Instant("2026-07-09T22:00Z"), Instant("2026-07-11T22:00Z")), (second.Start, second.End));
        Assert.Equal((Instant("2026-07-10T22:00Z"), Instant("2026-07-12T22:00Z")), (fourth.Start, fourth.End));
    }

    /// <summary>40 days to compare with, and so many of them as hot as those of the event.</summary>
    [Theory]
    [InlineData(4, 90, 1)]
    [InlineData(5, 90, 0)]
    [InlineData(5, 87, 1)]
    [InlineData(0, 99, 1)]
    public void A_day_is_hotter_than_the_percentage_of_the_others(int asHot, double percentage, int events)
    {
        (DateOnly, double)[] others =
        [
            .. Days("2024-07-01", [.. Enumerable.Repeat(32.0, asHot), .. Enumerable.Repeat(25.0, 20 - asHot)]),
            .. Days("2025-07-01", [.. Enumerable.Repeat(25.0, 20)]),
        ];
        var thresholds = EventThresholds.Read(new Dictionary<string, double>(EventThresholds.Initial.Values) { ["heat_percentage"] = percentage }).Thresholds!;

        Assert.Equal(events, HeatRule.Events(Three([.. Days("2026-07-10", 32, 32, 32), .. others]), thresholds).Count);
    }

    /// <summary>40 days are needed, and the event ends on the 12th: 20 in each year, if all of them are near enough.</summary>
    [Theory]
    [InlineData("06-27", 20, 1)] // 15 before the last day
    [InlineData("06-26", 20, 0)]
    [InlineData("07-06", 20, 1)] // up to 15 after the first
    [InlineData("07-07", 20, 0)]
    [InlineData("07-01", 19, 0)]
    public void Days_far_in_the_year_or_too_few_say_nothing(string from, int days, int events) =>
        Assert.Equal(events, Events(Three([
            .. Days("2026-07-10", 32, 32, 32), .. TwoYearsBefore.SelectMany(year => Days($"{year}-{from}", [.. Enumerable.Repeat(25.0, days)]))])).Count);

    [Theory]
    [InlineData(18, 1)]
    [InlineData(17, 0)]
    public void A_day_half_measured_is_not_compared_with(int hours, int events) =>
        Assert.Equal(events, Events([.. Enumerable.Range(1, 3).Select(id => new StationSeries(Place(id, 600), Series(
            [.. Hourly(Days("2026-07-10", 32, 32, 32)), .. Hourly(Around(TwoYearsBefore, 25), hours)])))]).Count);

    [Fact]
    public void One_other_year_is_not_enough() =>
        Assert.Empty(Events(Three([.. Days("2026-07-10", 32, 32, 32), .. Around([2025], 25)])));

    [Fact]
    public void Its_own_year_is_not_its_normal()
    {
        // Three weeks: most of the days around each are as hot
        var found = Assert.Single(Events(Three([.. Days("2026-07-01", [.. Enumerable.Repeat(32.0, 21)]), .. Around(TwoYearsBefore, 25)])));
        Assert.Equal((Instant("2026-06-30T22:00Z"), Instant("2026-07-21T22:00Z")), (found.Start, found.End));

        // The December before is of the same winter, though not of the same year
        Assert.Empty(Events(Three([
            .. Days("2026-01-02", 12, 12, 12), .. Days("2025-12-18", [.. Enumerable.Repeat(5.0, 14)]), .. Days("2024-12-18", [.. Enumerable.Repeat(5.0, 31)])])));
    }

    [Fact]
    public void The_years_after_count_as_those_before()
    {
        // With a day that the others do not have
        var found = Assert.Single(Events(Three([
            .. Days("2024-02-28", 15, 15, 15), .. Days("2025-02-10", [.. Enumerable.Repeat(5.0, 40)]), .. Days("2026-02-10", [.. Enumerable.Repeat(5.0, 40)])])));

        Assert.Equal((Instant("2024-02-27T23:00Z"), Instant("2024-03-01T23:00Z")), (found.Start, found.End));
    }

    [Fact]
    public void The_elevation_is_of_no_interest() =>
        Assert.Single(Events([.. Enumerable.Range(1, 3).Select(id => Of(id, null, [.. Days("2026-07-10", 32, 32, 32), .. Around(TwoYearsBefore, 25)]))]));

    [Fact]
    public void The_day_is_of_the_place()
    {
        // Midnight in Rome: 22:00 UTC of the day before
        (DateTimeOffset, double)[] hours =
        [
            (Instant("2026-07-09T22:00Z"), 32), (Instant("2026-07-11T12:00Z"), 32), (Instant("2026-07-12T21:00Z"), 32), .. Hourly(Around(TwoYearsBefore, 25)),
        ];

        var found = Assert.Single(Events([.. Enumerable.Range(1, 3).Select(id => new StationSeries(Place(id, 600), Series(hours)))]));

        Assert.Equal((Instant("2026-07-09T22:00Z"), Instant("2026-07-12T22:00Z")), (found.Start, found.End));
    }

    [Fact]
    public void The_day_the_clocks_change_is_longer()
    {
        var found = Assert.Single(Events(Three([
            .. Days("2026-10-23", 24, 24, 24), .. TwoYearsBefore.SelectMany(year => Days($"{year}-10-01", [.. Enumerable.Repeat(15.0, 50)]))])));

        Assert.Equal((Instant("2026-10-22T22:00Z"), Instant("2026-10-25T23:00Z")), (found.Start, found.End));
    }

    [Fact]
    public void Without_temperatures_there_is_nothing() =>
        Assert.Empty(Events(new StationSeries(Place(1, 600), new Dictionary<Parameter, HourGrid>()), new StationSeries(Place(2, 600), Series([]))));

    private static IReadOnlyList<NaturalEvent> Events(params StationSeries[] stations) => HeatRule.Events(stations, EventThresholds.Initial);

    /// <summary>The highest of each day from 10 July 2026, where 25 °C is the normal.</summary>
    private static StationSeries Station(int id, params double[] highs) =>
        Of(id, 600, [.. Days("2026-07-10", highs), .. Around(TwoYearsBefore, 25)]);

    private static StationSeries[] Alike(int stations, params double[] highs) => [.. Enumerable.Range(1, stations).Select(id => Station(id, highs))];

    private static StationSeries[] Three(IReadOnlyList<(DateOnly Day, double High)> days) => [.. Enumerable.Range(1, 3).Select(id => Of(id, 600, days))];

    private static StationSeries Of(int id, double? elevation, IEnumerable<(DateOnly Day, double High)> days) =>
        new(Place(id, elevation), Series([.. Hourly(days)]));

    private static IEnumerable<(DateOnly Day, double High)> Days(string from, params double[] highs) =>
        highs.Select((high, i) => (DateOnly.Parse(from, null).AddDays(i), high));

    /// <summary>From 15 June to 14 August of those years.</summary>
    private static IEnumerable<(DateOnly Day, double High)> Around(int[] years, double high) =>
        years.SelectMany(year => Days($"{year}-06-15", [.. Enumerable.Repeat(high, 61)]));

    /// <summary>The highest at noon UTC, and 20 °C less in the other hours.</summary>
    private static IEnumerable<(DateTimeOffset At, double Celsius)> Hourly(IEnumerable<(DateOnly Day, double High)> days, int hours = 22) =>
        days.SelectMany(d => Enumerable.Range(0, hours).Select(h => (new DateTimeOffset(d.Day, new(h, 0), TimeSpan.Zero), h == 12 ? d.High : d.High - 20)));

    private static StationPlace Place(int id, double? elevation) => new(id, $"S{id}", 45.7, 7.3, elevation);

    private static Dictionary<Parameter, HourGrid> Series(IEnumerable<(DateTimeOffset At, double Celsius)> hours) =>
        new() { [Parameter.Temperature] = HourGrid.Of([.. hours.OrderBy(h => h.At).Select(h => new HourValue(h.At, (float)h.Celsius))]) };

    private static DateTimeOffset Instant(string text) => DateTimeOffset.Parse(text, null);
}

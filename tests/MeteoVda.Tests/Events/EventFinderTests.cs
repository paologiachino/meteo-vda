using MeteoVda.Web.Data;
using MeteoVda.Web.Events;
using MeteoVda.Web.Source;
using static MeteoVda.Tests.Events.Hours;

namespace MeteoVda.Tests.Events;

/// <summary>Stations one north of the other, by their kilometres, at 1500 m unless said.</summary>
public sealed class EventFinderTests
{
    private const double KmPerDegree = 6371.0088 * Math.PI / 180;

    [Fact]
    public void A_snowfall_needs_three_stations()
    {
        Assert.Empty(Find(Snowy(1, 0, 60), Snowy(2, 5, 65)));

        var found = Assert.Single(Find(Snowy(1, 0, 60), Snowy(2, 5, 70), Snowy(3, 10, 65)));

        Assert.Equal((EventType.Snowfall, false), (found.Type, found.WithFoehn));
        Assert.Equal([2, 3, 1], found.Stations.Select(s => s.Station.Id)); // the most snow first
        Assert.Equal(found.Stations.Min(s => s.Spell.Start), found.Start);
        Assert.Equal(found.Stations.Max(s => s.Spell.End), found.End);
    }

    [Fact]
    public void And_they_must_be_near()
    {
        Assert.Empty(Find(Snowy(1, 0, 60), Snowy(2, 5, 60), Snowy(3, 60, 60)));
        Assert.Empty(Find(Snowy(1, 0, 60), Snowy(2, 5, 60), Snowy(3, null, 60)));
    }

    [Fact]
    public void One_station_that_saw_it_twice_is_one()
    {
        // It snows on the first without a pause, on the second twice: one event of two stations
        double?[] steady = [.. Same(50, 30), .. Enumerable.Range(1, 120).Select(h => (double?)(50 + (h / 2.0))), .. Same(110, 30)];
        double?[] twice = [.. Same(50, 30), 56, 62, .. Same(65, 72), 71, 77, .. Same(80, 30)];
        Assert.Equal(2, SnowRule.Spells(Grid(twice), EventThresholds.Initial).Count);

        Assert.Empty(Find(Station(1, 0, 1500, (Parameter.SnowDepth, steady)), Station(2, 5, 1500, (Parameter.SnowDepth, twice))));
    }

    [Fact]
    public void For_the_rain_one_station_is_enough()
    {
        var found = Assert.Single(Find(Rainy(1, 0, 1500, celsius: 10)));

        Assert.Equal((EventType.IntenseRain, At(1), At(1)), (found.Type, found.Start, found.End));
        Assert.False(found.Stations[0].Spell.MayBeSnow);
    }

    [Fact]
    public void A_storm_can_be_intense_and_prolonged() =>
        Assert.Equal([EventType.IntenseRain, EventType.ProlongedRain],
            Find(Station(1, 0, 1500, (Parameter.Temperature, Same(10, 30)), (Parameter.Precipitation, [20, 20, 20]))).Select(e => e.Type).Order());

    [Theory]
    [InlineData(14.9, 2000.0, 10.0, 1, false)]
    [InlineData(14.9, 2000.0, 0.0, 0, false)] // it snows there, so here too
    [InlineData(15.1, 1500.0, 0.0, 1, true)]
    [InlineData(5.0, 2001.0, 0.0, 1, true)]
    [InlineData(5.0, null, 0.0, 1, true)] // it cannot be compared
    public void Without_a_temperature_the_nearest_station_says_it(double km, double? elevation, double celsius, int events, bool mayBeSnow)
    {
        var found = Find(Rainy(1, 0, 1500, celsius: null), Station(2, km, elevation, (Parameter.Temperature, Same(celsius, 5))));

        Assert.Equal(events, found.Count);
        Assert.All(found, e => Assert.Equal(mayBeSnow, e.Stations[0].Spell.MayBeSnow));
    }

    [Fact]
    public void The_nearest_is_the_one_that_measured_that_hour()
    {
        var rainy = Rainy(1, 0, 1500, celsius: null);
        var silent = Station(2, 3, 1500, (Parameter.Temperature, [10, null, 10]));
        var cold = Station(3, 6, 1500, (Parameter.Temperature, Same(0, 5)));
        var mild = Station(4, 9, 1500, (Parameter.Temperature, Same(10, 5)));

        Assert.Empty(Find(rainy, mild, cold, silent));
    }

    [Fact]
    public void Foehn_is_at_several_stations_of_more_zones_at_the_same_elevation()
    {
        var found = Assert.Single(Find(Windy(1, 1500, "Cogne"), Windy(2, 1700, "Cogne"), Windy(3, 2000, "Ayas"), Windy(4, 3300, "Courmayeur")));

        Assert.Equal((EventType.Foehn, At(1), At(2)), (found.Type, found.Start, found.End));
        // With who saw it at another elevation
        Assert.Equal([1, 2, 3, 4], found.Stations.Select(s => s.Station.Id).Order());
    }

    [Fact]
    public void Less_than_that_is_not_foehn()
    {
        Assert.Empty(Find(Windy(1, 1500, "Cogne")));
        Assert.Empty(Find(Windy(1, 1500, "Cogne"), Windy(2, 1500, "Ayas"))); // two stations
        Assert.Empty(Find(Windy(1, 1500, "Cogne"), Windy(2, 1500, "Cogne"), Windy(3, 1500, "Aymavilles"))); // one zone
        Assert.Empty(Find(Windy(1, 1500, "Cogne"), Windy(2, 1700, "Cogne"), Windy(3, 2001, "Ayas"))); // more than 500 m
        Assert.Empty(Find(Windy(1, 1500, "Cogne"), Windy(2, 1500, "Cogne"), Windy(3, null, "Ayas")));
        Assert.Empty(Find(Windy(1, 1500, "Cogne"), Windy(2, 1500, "Cogne"), Windy(3, 1500, null)));
    }

    [Fact]
    public void It_must_be_foehn_there_in_the_same_hours()
    {
        // From one to the next, but never at all three
        Assert.Empty(Find(Windy(1, 1500, "Cogne"), Windy(2, 1500, "Ayas", 1), Windy(3, 1500, "Ayas", 2)));
        Assert.Single(Find(Windy(1, 1500, "Cogne"), Windy(2, 1500, "Ayas", 1), Windy(3, 1500, "Ayas", 1)));
    }

    [Fact]
    public void How_many_stations_and_zones_can_change()
    {
        StationSeries[] two = [Windy(1, 1500, "Cogne"), Windy(2, 1500, "Cogne")];

        Assert.Empty(EventFinder.Find(two, With(("foehn_stations_together", 2))));
        Assert.Single(EventFinder.Find(two, With(("foehn_stations_together", 2), ("foehn_zones_together", 1))));
    }

    [Theory]
    [InlineData(2, false)]
    [InlineData(3, true)]
    public void The_heat_says_when_foehn_blew(int windy, bool withFoehn)
    {
        // The years after are its normal
        StationSeries[] warm = [.. Enumerable.Range(10, 3).Select(id => Station(id, 0, 1500, (Parameter.Temperature, [.. Same(12, 80), .. Same(5, 3 * 8760)])))];

        var found = Find([.. warm, .. Enumerable.Range(1, windy).Select(id => Windy(id, 1500, id == 1 ? "Cogne" : "Ayas"))]);

        Assert.Equal(withFoehn, Assert.Single(found, e => e.Type == EventType.Heat).WithFoehn);
        Assert.DoesNotContain(found, e => e.Type == EventType.Foehn && e.WithFoehn);
    }

    [Fact]
    public void Foehn_of_other_days_is_not_of_the_heat()
    {
        StationSeries[] warm = [.. Enumerable.Range(10, 3).Select(id => Station(id, 0, 1500, (Parameter.Temperature, [.. Same(5, 72), .. Same(12, 80), .. Same(5, 3 * 8760)])))];

        Assert.False(Assert.Single(Find([.. warm, Windy(1, 1500, "Cogne"), Windy(2, 1500, "Cogne"), Windy(3, 1500, "Ayas")]), e => e.Type == EventType.Heat).WithFoehn);
    }

    [Fact]
    public void The_latest_come_first() =>
        Assert.Equal([At(100), At(1)], Find(Rainy(1, 0, 1500, 10), Station(2, 90, 1500, (Parameter.Precipitation, [.. Same(0, 100), 20]))).Select(e => e.Start));

    [Fact]
    public void Nothing_gives_nothing()
    {
        Assert.Empty(Find());
        Assert.Empty(Find(Station(1, 0, 1500), Station(2, null, null)));
    }

    private static IReadOnlyList<NaturalEvent> Find(params StationSeries[] stations) => EventFinder.Find(stations, EventThresholds.Initial);

    private static StationSeries Snowy(int id, double? km, double depth) => Station(id, km, 1500, (Parameter.SnowDepth, [.. Same(50, 30), (50 + depth) / 2, .. Same(depth, 30)]));

    private static StationSeries Rainy(int id, double km, double? elevation, double? celsius) =>
        Station(id, km, elevation, (Parameter.Precipitation, [0, 20, 0]), (Parameter.Temperature, Same(celsius, 3)));

    /// <summary>With foehn from the hour after that one to the next.</summary>
    private static StationSeries Windy(int id, double? elevation, string? municipality, int hour = 0)
    {
        var station = Station(id, 0, elevation,
            (Parameter.Temperature, [.. Same(0, hour + 1), 5, 5]), (Parameter.Humidity, [.. Same(90, hour + 1), 40, 40]), (Parameter.WindSpeed, [.. Same(1, hour + 1), 8, 8]));
        return station with { Station = station.Station with { Municipality = municipality } };
    }

    private static EventThresholds With(params (string Name, double Value)[] changes)
    {
        var values = new Dictionary<string, double>(EventThresholds.Initial.Values);
        foreach (var (name, value) in changes)
        {
            values[name] = value;
        }
        return EventThresholds.Read(values).Thresholds!;
    }

    private static StationSeries Station(int id, double? km, double? elevation, params (Parameter Parameter, IEnumerable<double?> Values)[] series) => new(
        new(id, $"S{id}", km is null ? null : 45.5 + (km / KmPerDegree), km is null ? null : 7.3, elevation, null),
        series.ToDictionary(s => s.Parameter, s => Grid(s.Values)));
}

using MeteoVda.Web.Conditions;
using MeteoVda.Web.Data;
using MeteoVda.Web.Source;

namespace MeteoVda.Tests;

/// <summary>Made-up stations around a point at 1500 m, unless they are said to be recorded.</summary>
public sealed class NearbyConditionsTests
{
    private const double KmPerDegree = 6371.0088 * Math.PI / 180;

    private static readonly DateTimeOffset Now = new(2026, 12, 24, 14, 56, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset LastHour = new(2026, 12, 24, 14, 0, 0, TimeSpan.Zero);
    private static readonly Point Here = new(45.7, 7.3, 1500);

    [Fact]
    public void The_nearest_suitable_station_is_taken()
    {
        var conditions = At(
            Station(1, 9, 1600, (Parameter.Temperature, [-1])),
            Station(2, 4.24, 1810.4, (Parameter.Temperature, [-3])),
            Station(3, 1, 1500, (Parameter.Humidity, [80])));

        Assert.Equal(new CurrentValue(-3, "°C", LastHour, new(2, "S2", Here.Latitude + (4.24 / KmPerDegree), Here.Longitude, 1810.4), 4.2, 310), conditions.Current.Temperature);
        Assert.Equal(3, conditions.Current.Humidity?.Station.Id); // each parameter on its own
        Assert.Null(conditions.Current.SnowDepth);
    }

    [Theory]
    [InlineData(14.9, 1500, true)]
    [InlineData(15.1, 1500, false)]
    [InlineData(1, 2000, true)]
    [InlineData(1, 2001, false)]
    [InlineData(1, 1000, true)]
    [InlineData(1, 999, false)]
    public void A_station_too_far_says_nothing(double km, double elevation, bool suitable)
    {
        var conditions = At(Station(1, km, elevation, (Parameter.Temperature, Hours(24, 5)), (Parameter.Precipitation, Hours(24, 1)), (Parameter.SnowDepth, Hours(78, 50))));

        Assert.Equal(suitable, conditions.Current.Temperature is not null);
        Assert.Equal(suitable, conditions.Last24Hours.Temperature is not null);
        Assert.Equal(suitable, conditions.Last24Hours.Precipitation is not null);
        Assert.Equal(suitable, conditions.Last72Hours.SnowDepthChange is not null);
    }

    [Fact]
    public void Distance_is_the_same_east_and_north()
    {
        var east = new StationData(1, "S", Here.Latitude, Here.Longitude + (10 / KmPerDegree / Math.Cos(Here.Latitude * Math.PI / 180)), 1500,
            Series((Parameter.Temperature, [1])));

        Assert.Equal(10, NearbyConditions.At(Here, [east], Now).Current.Temperature?.DistanceKm);
    }

    [Fact]
    public void A_station_a_little_lower_has_no_minus_zero()
    {
        var difference = At(Station(1, 1, 1499.8, (Parameter.Temperature, [1]))).Current.Temperature!.ElevationDifferenceM!.Value;

        Assert.Equal(0, difference);
        Assert.False(double.IsNegative(difference));
    }

    [Theory]
    [InlineData(6, 0, true)]
    [InlineData(6, 1, false)]
    public void A_stopped_station_gives_nothing_as_current(int hours, int minutes, bool current)
    {
        var station = Station(1, 1, 1500, (Parameter.Temperature, [5]));

        var conditions = NearbyConditions.At(Here, [station], LastHour.AddHours(hours).AddMinutes(minutes));

        Assert.Equal(current, conditions.Current.Temperature is not null);
    }

    [Fact]
    public void A_stopped_station_gives_way_to_the_next()
    {
        var conditions = At(
            Station(1, 1, 1500, (Parameter.Temperature, [5, null, null, null, null, null, null, null])),
            Station(2, 8, 1500, (Parameter.Temperature, [6, 7])));

        Assert.Equal((2, 7), (conditions.Current.Temperature?.Station.Id, conditions.Current.Temperature?.Value));
    }

    [Fact]
    public void A_value_of_the_future_is_not_the_current_one()
    {
        var station = new StationData(1, "S", Here.Latitude, Here.Longitude, 1500, new Dictionary<Parameter, IReadOnlyList<HourValue>>
        {
            [Parameter.Temperature] = [new(LastHour, 5), new(LastHour.AddHours(2), 30)],
        });

        Assert.Equal(5, NearbyConditions.At(Here, [station], Now).Current.Temperature?.Value);
    }

    [Fact]
    public void The_wind_direction_goes_with_the_speed()
    {
        // Calm now: the direction of an hour ago, or of another station, is not that of this air
        var calm = At(
            Station(1, 1, 1500, (Parameter.WindSpeed, [3.8, 0]), (Parameter.WindDirection, [158, null])),
            Station(2, 2, 1500, (Parameter.WindSpeed, [5]), (Parameter.WindDirection, [90])));
        Assert.Equal(0, calm.Current.WindSpeed?.Value);
        Assert.Null(calm.Current.WindDirection);

        var windy = At(Station(1, 1, 1500, (Parameter.WindSpeed, [3.8]), (Parameter.WindDirection, [158])));
        Assert.Equal(158, windy.Current.WindDirection?.Value);

        // A direction alone means nothing
        Assert.Null(At(Station(1, 1, 1500, (Parameter.WindDirection, [158]))).Current.WindDirection);
    }

    [Fact]
    public void A_period_has_its_hours_and_no_others()
    {
        // 30 hours, the first 6 out of the period
        double?[] temperatures = [.. Enumerable.Repeat<double?>(-20, 6), -9.4, .. Enumerable.Repeat<double?>(0, 22), 3];
        double?[] rain = [.. Enumerable.Repeat<double?>(10, 6), .. Enumerable.Repeat<double?>(0.1, 24)];

        var day = At(Station(1, 1, 1500, (Parameter.Temperature, temperatures), (Parameter.Precipitation, rain))).Last24Hours;

        Assert.Equal((-9.4, 3, 24), (day.Temperature!.Min, day.Temperature.Max, day.Temperature.Hours));
        Assert.Equal((2.4, 24, "mm"), (day.Precipitation!.Total, day.Precipitation.Hours, day.Precipitation.Unit));
    }

    [Fact]
    public void A_period_says_when_it_was_measured()
    {
        // The collection stopped 36 hours ago: half of the 72 hours are there, the older half
        var stopped = Now.AddHours(-36);
        var station = Station(1, 1, 1500, stopped,
            (Parameter.Temperature, Hours(48, 1)), (Parameter.Precipitation, Hours(48, 1)), (Parameter.SnowDepth, Hours(78, 50)));

        var conditions = NearbyConditions.At(Here, [station], Now).Last72Hours;

        var (first, last) = (LastHour.AddHours(-71), LastHour.AddHours(-36));
        Assert.Equal((first, last, 36), (conditions.Temperature!.FirstMeasuredAt, conditions.Temperature.LastMeasuredAt, conditions.Temperature.Hours));
        Assert.Equal((first, last, 36), (conditions.Precipitation!.FirstMeasuredAt, conditions.Precipitation.LastMeasuredAt, conditions.Precipitation.Hours));
        Assert.Null(conditions.SnowDepthChange); // no recent hours to compare

        var change = At(Station(1, 1, 1500, (Parameter.SnowDepth, Hours(78, 50)))).Last24Hours.SnowDepthChange!;
        Assert.Equal((LastHour.AddHours(-29), LastHour), (change.FirstMeasuredAt, change.LastMeasuredAt));
    }

    [Theory]
    [InlineData(12, true)]
    [InlineData(11, false)]
    public void A_total_says_how_many_hours_it_has(int hours, bool enough)
    {
        var total = At(Station(1, 1, 1500, (Parameter.Precipitation, Hours(hours, 1)))).Last24Hours.Precipitation;

        Assert.Equal(enough ? hours : null, total?.Hours);
    }

    [Theory]
    // Just before the next reading of the source, and a station that stopped
    [InlineData(5, true)]
    [InlineData(7, false)]
    public void The_change_in_snow_depth_waits_for_the_next_reading(int silent, bool said)
    {
        // 30 cm fell ten hours before the last value
        double?[] snow = [.. Hours(68 + 6, 100), .. Hours(10, 130), .. Enumerable.Repeat<double?>(null, silent)];

        var conditions = At(Station(1, 1, 1500, (Parameter.SnowDepth, snow)));

        var last = LastHour.AddHours(-silent);
        Assert.Equal(said ? 30 : null, conditions.Last24Hours.SnowDepthChange?.Value);
        Assert.Equal(said ? 30 : null, conditions.Last72Hours.SnowDepthChange?.Value);
        // Over 24 hours all the same, up to the last value there is
        Assert.Equal(said ? last.AddHours(-29) : null, conditions.Last24Hours.SnowDepthChange?.FirstMeasuredAt);
        Assert.Equal(said ? last : null, conditions.Last24Hours.SnowDepthChange?.LastMeasuredAt);
    }

    [Fact]
    public void No_winter_precipitation_is_not_zero()
    {
        // Recorded: the rain gauge stops for the winter on 27 October at 9
        var now = new DateTimeOffset(2026, 10, 28, 8, 30, 0, TimeSpan.Zero);
        var stopped = RecordedStation(1, 1, "values-1340-end-of-season.json");
        Assert.Null(NearbyConditions.At(Here, [stopped], now).Last24Hours.Precipitation);
        Assert.NotNull(NearbyConditions.At(Here, [stopped], now).Last24Hours.Temperature);

        var dry = Station(2, 10, 1500, now, (Parameter.Precipitation, Hours(24, 0)));
        var total = NearbyConditions.At(Here, [stopped, dry], now).Last24Hours.Precipitation;
        Assert.Equal((2, 0), (total?.Station.Id, total?.Total));
    }

    [Fact]
    public void The_snow_change_ignores_single_wrong_values()
    {
        double?[] snow = [.. Hours(77, 100), 160];
        Assert.Equal(0, At(Station(1, 1, 1500, (Parameter.SnowDepth, snow))).Last24Hours.SnowDepthChange?.Value);

        // A snowfall of 30 cm ten hours ago
        double?[] fresh = [.. Hours(68, 100), .. Hours(10, 130)];
        var conditions = At(Station(1, 1, 1500, (Parameter.SnowDepth, fresh)));
        Assert.Equal((30, 30), (conditions.Last24Hours.SnowDepthChange?.Value, conditions.Last72Hours.SnowDepthChange?.Value));
    }

    [Fact]
    public void The_snow_change_of_a_noisy_station()
    {
        // Recorded: from 24 to 45 cm in the last two hours. Medians 34.35 and 49.8
        var station = RecordedStation(1, 1, "values-1700-3-days.json");

        Assert.Equal(-15.5, NearbyConditions.At(Here, [station], Now).Last24Hours.SnowDepthChange?.Value);
    }

    [Theory]
    [InlineData(3, true)]
    [InlineData(2, false)]
    public void The_snow_change_needs_enough_values_at_both_ends(int values, bool enough)
    {
        // The last six hours complete, "values" of the six that end 24 hours ago
        var start = LastHour.AddHours(-29);
        var station = new StationData(1, "S", Here.Latitude, Here.Longitude, 1500, new Dictionary<Parameter, IReadOnlyList<HourValue>>
        {
            [Parameter.SnowDepth] =
            [
                .. Enumerable.Range(0, values).Select(i => new HourValue(start.AddHours(i), 90)),
                .. Enumerable.Range(24, 6).Select(i => new HourValue(start.AddHours(i), 100)),
            ],
        });

        Assert.Equal(enough ? 10 : null, NearbyConditions.At(Here, [station], Now).Last24Hours.SnowDepthChange?.Value);
    }

    [Fact]
    public void Elevations_that_are_missing()
    {
        var known = Station(1, 5, 3000, (Parameter.Temperature, [-8]));
        var unknown = Station(2, 1, null, (Parameter.Temperature, [-1]));

        // A point without elevation: the distance only, and it is said
        var value = NearbyConditions.At(Here with { ElevationMeters = null }, [known], Now).Current.Temperature;
        Assert.Equal((1, null), (value?.Station.Id, value?.ElevationDifferenceM));
        Assert.Equal(2, NearbyConditions.At(Here with { ElevationMeters = null }, [known, unknown], Now).Current.Temperature?.Station.Id);

        // A station without elevation cannot be compared with a point that has one
        Assert.Null(NearbyConditions.At(Here, [known, unknown], Now).Current.Temperature);
    }

    private static PointConditions At(params StationData[] stations) => NearbyConditions.At(Here, stations, Now);

    private static double?[] Hours(int count, double value) => [.. Enumerable.Repeat<double?>(value, count)];

    /// <summary>A station so many km north, whose values end with the last whole hour.</summary>
    private static StationData Station(int id, double km, double? elevation, params (Parameter, double?[])[] values) =>
        Station(id, km, elevation, Now, values);

    private static StationData Station(int id, double km, double? elevation, DateTimeOffset now, params (Parameter, double?[])[] values) =>
        new(id, $"S{id}", Here.Latitude + (km / KmPerDegree), Here.Longitude, elevation, Series(now, values));

    private static StationData RecordedStation(int id, double km, string file) =>
        new(id, $"S{id}", Here.Latitude + (km / KmPerDegree), Here.Longitude, 1500, SourceValues.Parse(Recorded.Read(file))
            .Where(r => r.Value is not null)
            .GroupBy(r => r.Parameter)
            .ToDictionary(g => g.Key, IReadOnlyList<HourValue> (g) => [.. g.Select(r => new HourValue(r.At, (float)r.Value!.Value))]));

    private static Dictionary<Parameter, IReadOnlyList<HourValue>> Series(params (Parameter, double?[])[] values) => Series(Now, values);

    private static Dictionary<Parameter, IReadOnlyList<HourValue>> Series(DateTimeOffset now, (Parameter Parameter, double?[] Values)[] values)
    {
        var last = new DateTimeOffset(now.Year, now.Month, now.Day, now.Hour, 0, 0, TimeSpan.Zero);
        return values.ToDictionary(v => v.Parameter, IReadOnlyList<HourValue> (v) =>
        [
            .. v.Values.Select((value, i) => (value, at: last.AddHours(i - v.Values.Length + 1)))
                .Where(x => x.value is not null).Select(x => new HourValue(x.at, (float)x.value!.Value)),
        ]);
    }
}

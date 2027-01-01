using MeteoVda.Web.Events;
using static MeteoVda.Tests.Events.Hours;

namespace MeteoVda.Tests.Events;

/// <summary>Stations one north of the other, by their kilometres.</summary>
public sealed class EventGroupingTests
{
    private const double KmPerDegree = 6371.0088 * Math.PI / 180;

    [Theory]
    [InlineData(19.9, 1)]
    [InlineData(20.1, 2)]
    public void Near_stations_are_one_event(double km, int events) => Assert.Equal(events, Group(Spell(1, 0, 0, 5), Spell(2, km, 0, 5)).Length);

    [Fact]
    public void They_are_near_in_a_chain() =>
        Assert.Equal(["1 2 3"], Group(Spell(1, 0, 0, 5), Spell(3, 30, 0, 5), Spell(2, 15, 0, 5)));

    [Theory]
    [InlineData(5, 1)]
    [InlineData(6, 2)]
    public void Their_times_touch(int start, int events) => Assert.Equal(events, Group(Spell(1, 0, 0, 5), Spell(2, 1, start, 9)).Length);

    [Fact]
    public void One_station_can_have_two_events() => Assert.Equal(["1", "1"], Group(Spell(1, 0, 0, 5), Spell(1, 0, 50, 55)));

    [Fact]
    public void Without_a_position_a_station_is_near_itself_only()
    {
        Assert.Equal(["1", "2", "3"], Group(Spell(1, 0, 0, 5), Spell(2, null, 0, 5), Spell(3, null, 0, 5)));
        Assert.Equal(["2 2"], Group(Spell(2, null, 0, 5), Spell(2, null, 5, 9)));
    }

    [Fact]
    public void The_distance_can_have_no_limit() =>
        Assert.Equal(["1 2 3"], Groups(null, Spell(1, 0, 0, 5), Spell(2, 90, 0, 5), Spell(3, null, 0, 5)));

    [Fact]
    public void Nothing_gives_nothing() => Assert.Empty(EventGrouping.Group([], 20));

    private static string[] Group(params StationSpell[] spells) => Groups(20, spells);

    private static string[] Groups(double? withinKm, params StationSpell[] spells) =>
        [.. EventGrouping.Group(spells, withinKm).Select(g => string.Join(' ', g.Select(s => s.Station.Id).Order())).Order()];

    private static StationSpell Spell(int station, double? km, int start, int end) => new(
        new(station, $"S{station}", km is null ? null : 45.5 + (km / KmPerDegree), km is null ? null : 7.3, 1500, null),
        new(At(start), At(end), []));
}

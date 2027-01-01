using MeteoVda.Web.Conditions;

namespace MeteoVda.Web.Events;

/// <summary>What several stations measured, put together when it is the same event.</summary>
public static class EventGrouping
{
    /// <summary>
    /// Spells whose times overlap, or touch, at stations within that distance. In a chain: the first and
    /// the last can be farther apart. Null: any distance. A station without a position is near itself only.
    /// </summary>
    public static IReadOnlyList<IReadOnlyList<StationSpell>> Group(IReadOnlyList<StationSpell> spells, double? withinKm)
    {
        var (left, groups) = (spells.ToList(), new List<IReadOnlyList<StationSpell>>());
        while (left.Count > 0)
        {
            var group = new List<StationSpell> { left[0] };
            left.RemoveAt(0);
            // The group grows while it is read, until nobody has other neighbours
            for (var i = 0; i < group.Count; i++)
            {
                group.AddRange(left.Where(s => AreTogether(group[i], s, withinKm)).ToList());
                left.RemoveAll(s => AreTogether(group[i], s, withinKm));
            }
            groups.Add(group);
        }
        return groups;
    }

    private static bool AreTogether(StationSpell one, StationSpell other, double? withinKm) =>
        one.Spell.Start <= other.Spell.End && other.Spell.Start <= one.Spell.End
        && (withinKm is not { } km || one.Station.Id == other.Station.Id || DistanceKm(one.Station, other.Station) <= km);

    /// <summary>Null when one of them has no position.</summary>
    internal static double? DistanceKm(StationPlace one, StationPlace other) =>
        one is { Latitude: { } latitude, Longitude: { } longitude } && other is { Latitude: { } otherLatitude, Longitude: { } otherLongitude }
            ? NearbyConditions.DistanceKm(latitude, longitude, otherLatitude, otherLongitude)
            : null;
}

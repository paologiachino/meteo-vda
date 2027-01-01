using MeteoVda.Web.Data;

namespace MeteoVda.Web.Conditions;

/// <summary>A change of the depth that is more likely the sensor than the snow, and the hour it was measured.</summary>
public sealed record SnowJump(DateTimeOffset At, decimal Centimeters);

/// <summary>The hours without the values that came back, and the jumps left in them.</summary>
public sealed record SnowReading(IReadOnlyList<HourValue> Hours, IReadOnlyList<SnowJump> Jumps);

/// <summary>
/// Tells the snow from its sensor, which is noisy (docs/source-notes.md). A sudden change is snow
/// unless it is too much for it. When the depth comes back in the hours after it was the sensor: what was
/// calculated in the meantime is then calculated again without those values.
/// The archive keeps what was measured: only what is calculated leaves values out.
/// </summary>
public static class SnowSensor
{
    /// <summary>From one hour to the next: up to this nobody looks whether it comes back.</summary>
    public const decimal SuspiciousStepCm = 10;

    /// <summary>
    /// The most that can be snow: more is the sensor, also when it stays. Chosen on the archive, where
    /// the stations around confirm snowfalls of 45 and 48 cm.
    /// </summary>
    public const decimal LargestSnowStepCm = 50;

    /// <summary>Behind some missing hours it can have snowed so much in each, and not more.</summary>
    public const decimal FastestSnowCmPerHour = 5;

    /// <summary>What comes back later than this was not a wrong value for a moment.</summary>
    public const int HoursToComeBack = 6;

    /// <param name="hours">In order of time.</param>
    public static SnowReading Read(IReadOnlyList<HourValue> hours)
    {
        var kept = new List<HourValue>(hours.Count);
        var jumps = new List<SnowJump>();
        for (var i = 0; i < hours.Count; i++)
        {
            if (kept.Count > 0)
            {
                // From the last hour kept: a jump can hide behind a missing one
                var change = hours[i].Exact() - kept[^1].Exact();
                var couldHaveSnowed = FastestSnowCmPerHour * (decimal)(hours[i].At - kept[^1].At).TotalHours;
                if (Math.Abs(change) > Math.Max(SuspiciousStepCm, couldHaveSnowed))
                {
                    if (BackAt(hours, i, kept[^1].Exact(), change) is { } back)
                    {
                        // The hour it came back is judged as any other
                        i = back - 1;
                        continue;
                    }
                    if (Math.Abs(change) > Math.Max(LargestSnowStepCm, couldHaveSnowed))
                    {
                        jumps.Add(new(hours[i].At, Math.Abs(change)));
                    }
                }
            }
            kept.Add(hours[i]);
        }
        return new(kept, jumps);
    }

    /// <summary>
    /// The first of the hours after in which most of the change is gone, or null. Snow settles too, but
    /// not by half in a few hours.
    /// </summary>
    private static int? BackAt(IReadOnlyList<HourValue> hours, int changed, decimal before, decimal change)
    {
        var near = Math.Min(Math.Abs(change) / 2, SuspiciousStepCm);
        for (var i = changed + 1; i < hours.Count && hours[i].At - hours[changed].At <= TimeSpan.FromHours(HoursToComeBack); i++)
        {
            // Also beyond the depth of before, on the other side
            if ((hours[i].Exact() - before) * Math.Sign(change) <= near)
            {
                return i;
            }
        }
        return null;
    }
}

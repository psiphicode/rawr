using System.Collections.Frozen;

namespace Rawr.Core.ChallengeItems;

public static class StatAffinity
{
    public static IReadOnlySet<PrimaryStat> Freeze(IEnumerable<PrimaryStat> affinities)
    {
        ArgumentNullException.ThrowIfNull(affinities);

        PrimaryStat[] values = affinities.ToArray();
        foreach (PrimaryStat value in values)
        {
            if (!Enum.IsDefined(value))
            {
                throw new ArgumentOutOfRangeException(
                    nameof(affinities),
                    value,
                    "A stat affinity must be a supported primary stat.");
            }
        }

        return values.ToFrozenSet();
    }
}

using System.Collections.ObjectModel;
using Rawr.Core.ChallengeItems;

namespace Rawr.Core.Runs;

public sealed record RunDrawState
{
    public RunDrawState(
        long revision,
        IEnumerable<ItemKey> activeItemKeys,
        IEnumerable<ItemKey> completedItemKeys,
        IEnumerable<ItemKey> abandonedItemKeys)
    {
        if (revision < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(revision), revision, "A draw state revision cannot be negative.");
        }

        Revision = revision;
        ActiveItemKeys = FreezeKeys(activeItemKeys, nameof(activeItemKeys));
        CompletedItemKeys = FreezeKeys(completedItemKeys, nameof(completedItemKeys));
        AbandonedItemKeys = FreezeKeys(abandonedItemKeys, nameof(abandonedItemKeys));
    }

    public long Revision { get; }

    public IReadOnlyList<ItemKey> ActiveItemKeys { get; }

    public IReadOnlyList<ItemKey> CompletedItemKeys { get; }

    public IReadOnlyList<ItemKey> AbandonedItemKeys { get; }

    private static IReadOnlyList<ItemKey> FreezeKeys(IEnumerable<ItemKey> keys, string parameterName)
    {
        ArgumentNullException.ThrowIfNull(keys);

        ItemKey[] frozenKeys = keys
            .Select(key => key ?? throw new ArgumentException("A draw state key cannot be null.", parameterName))
            .Distinct()
            .OrderBy(key => key.Value, StringComparer.Ordinal)
            .ToArray();
        return new ReadOnlyCollection<ItemKey>(frozenKeys);
    }
}

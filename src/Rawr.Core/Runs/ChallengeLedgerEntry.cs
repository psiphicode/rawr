using Rawr.Core.ChallengeItems;

namespace Rawr.Core.Runs;

public sealed record ChallengeLedgerEntry
{
    public ChallengeLedgerEntry(
        RunId runId,
        ItemKey itemKey,
        RunLifecycle lifecycle,
        DateTimeOffset occurredAtUtc)
    {
        ArgumentNullException.ThrowIfNull(runId);
        ArgumentNullException.ThrowIfNull(itemKey);

        if (lifecycle is not RunLifecycle.Completed and not RunLifecycle.Abandoned)
        {
            throw new ArgumentOutOfRangeException(nameof(lifecycle), lifecycle, "Ledger entries must be completed or abandoned.");
        }

        if (occurredAtUtc.Offset != TimeSpan.Zero)
        {
            throw new ArgumentException("A ledger timestamp must be UTC.", nameof(occurredAtUtc));
        }

        RunId = runId;
        ItemKey = itemKey;
        Lifecycle = lifecycle;
        OccurredAtUtc = occurredAtUtc;
    }

    public RunId RunId { get; }

    public ItemKey ItemKey { get; }

    public RunLifecycle Lifecycle { get; }

    public DateTimeOffset OccurredAtUtc { get; }
}

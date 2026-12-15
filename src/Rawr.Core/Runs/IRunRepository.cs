using Rawr.Core.ChallengeItems;

namespace Rawr.Core.Runs;

public interface IRunRepository
{
    RunSnapshot? GetActive();

    RunDrawState GetDrawState();

    RunSnapshot Get(RunId runId);

    RunCommitResult Commit(RunSnapshot run, long expectedDrawStateRevision);

    RunSnapshot UpdateBuildState(RunId runId, long expectedVersion, RunBuildState buildState);
    RunSnapshot UpdateVictoryCondition(RunId runId, long expectedVersion, VictoryCondition condition);

    RunSnapshot Complete(RunId runId, long expectedVersion, DateTimeOffset completedAtUtc);

    RunSnapshot Abandon(RunId runId, long expectedVersion, DateTimeOffset abandonedAtUtc);

    void RestoreAbandonedItem(ItemKey itemKey, long expectedDrawStateRevision);

    IReadOnlyList<ChallengeLedgerEntry> GetLedger();

    IReadOnlyList<ItemKey> GetPriorCompletions();

    void UpdatePriorCompletions(IReadOnlyCollection<ItemKey> itemKeys, bool completed, long expectedDrawStateRevision);

    IReadOnlyList<ItemKey> GetAbandonedItemKeys();
}

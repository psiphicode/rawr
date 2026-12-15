using Rawr.Core.ChallengeItems;
using Rawr.Core.Runs;

namespace Rawr.Core.Tests.TestDoubles;

public sealed class InMemoryRunRepository : IRunRepository
{
    public RunSnapshot UpdateVictoryCondition(RunId runId, long expectedVersion, VictoryCondition condition)
    {
        lock (_gate)
        {
            var existing = GetExpectedActiveRun(runId, expectedVersion);
            var updated = existing.WithVictoryCondition(condition).WithVersion(existing.Version + 1);
            _runs[runId] = updated;
            return updated;
        }
    }
    private static readonly TimeSpan SynchronizationTimeout = TimeSpan.FromSeconds(5);

    private readonly object _gate = new();
    private readonly Dictionary<RunId, RunSnapshot> _runs = [];
    private readonly List<ChallengeLedgerEntry> _ledger = [];
    private readonly HashSet<ItemKey> _abandonedItemKeys = [];
    private readonly HashSet<ItemKey> _priorCompletions = [];
    private readonly object _commitPauseGate = new();
    private long _drawStateRevision;
    private Barrier? _commitBarrier;
    private CancellationToken _commitBarrierCancellationToken;
    private ManualResetEventSlim? _lifecycleStateChangeReached;
    private ManualResetEventSlim? _allowLifecycleUpdate;
    private ManualResetEventSlim? _drawStateRequested;
    private ManualResetEventSlim? _pausedCommitReached;
    private ManualResetEventSlim? _allowPausedCommit;
    private bool _pauseNextCommit;

    public RunSnapshot? GetActive()
    {
        lock (_gate)
        {
            return _runs.Values.SingleOrDefault(run => run.Lifecycle == RunLifecycle.Active);
        }
    }

    public RunSnapshot Get(RunId runId)
    {
        ArgumentNullException.ThrowIfNull(runId);

        lock (_gate)
        {
            return _runs[runId];
        }
    }

    public RunDrawState GetDrawState()
    {
        _drawStateRequested?.Set();
        lock (_gate)
        {
            return new RunDrawState(
                _drawStateRevision,
                _runs.Values.Where(run => run.Lifecycle == RunLifecycle.Active).Select(run => run.Item.Key),
                _ledger.Where(entry => entry.Lifecycle == RunLifecycle.Completed).Select(entry => entry.ItemKey).Concat(_priorCompletions),
                _abandonedItemKeys.Except(_priorCompletions));
        }
    }

    public RunCommitResult Commit(RunSnapshot run, long expectedDrawStateRevision)
    {
        ArgumentNullException.ThrowIfNull(run);
        PauseBeforeCommit();
        if (_commitBarrier is { } barrier
            && !barrier.SignalAndWait(SynchronizationTimeout, _commitBarrierCancellationToken))
        {
            throw new TimeoutException("Concurrent commit participants did not reach the synchronization gate in time.");
        }

        lock (_gate)
        {
            if (_drawStateRevision != expectedDrawStateRevision)
            {
                return new StaleRunDrawState();
            }

            if (_runs.Values.Any(snapshot => snapshot.Lifecycle == RunLifecycle.Active))
            {
                throw new RunConflictException("An active run already exists.");
            }

            if (run.Lifecycle != RunLifecycle.Active
                || run.BuildState != RunBuildState.Pending
                || run.Version != 0
                || _runs.ContainsKey(run.Id))
            {
                throw new RunConflictException("The run cannot be committed with its current version token.");
            }

            RunSnapshot committed = run.WithVersion(1);
            _runs.Add(committed.Id, committed);
            _drawStateRevision++;
            _commitBarrier = null;
            return new RunCommitted(committed);
        }
    }

    public RunSnapshot UpdateBuildState(RunId runId, long expectedVersion, RunBuildState buildState)
    {
        lock (_gate)
        {
            RunSnapshot existing = GetExpectedActiveRun(runId, expectedVersion);
            RunSnapshot updated = existing.TransitionBuildState(buildState).WithVersion(existing.Version + 1);
            _runs[updated.Id] = updated;
            return updated;
        }
    }

    public RunSnapshot Complete(RunId runId, long expectedVersion, DateTimeOffset completedAtUtc)
    {
        lock (_gate)
        {
            RunSnapshot existing = GetExpectedActiveRun(runId, expectedVersion);
            RunSnapshot completed = existing.Complete().WithVersion(existing.Version + 1);
            var entry = new ChallengeLedgerEntry(
                completed.Id,
                completed.Item.Key,
                RunLifecycle.Completed,
                completedAtUtc);

            _runs[completed.Id] = completed;
            _ledger.Add(entry);
            _drawStateRevision++;
            PauseAfterLifecycleStateChange();
            return completed;
        }
    }

    public RunSnapshot Abandon(RunId runId, long expectedVersion, DateTimeOffset abandonedAtUtc)
    {
        lock (_gate)
        {
            RunSnapshot existing = GetExpectedActiveRun(runId, expectedVersion);
            RunSnapshot abandoned = existing.Abandon().WithVersion(existing.Version + 1);
            var entry = new ChallengeLedgerEntry(
                abandoned.Id,
                abandoned.Item.Key,
                RunLifecycle.Abandoned,
                abandonedAtUtc);

            _runs[abandoned.Id] = abandoned;
            _ledger.Add(entry);
            _abandonedItemKeys.Add(abandoned.Item.Key);
            _drawStateRevision++;
            PauseAfterLifecycleStateChange();
            return abandoned;
        }
    }

    public void RestoreAbandonedItem(ItemKey itemKey, long expectedDrawStateRevision)
    {
        ArgumentNullException.ThrowIfNull(itemKey);
        if (expectedDrawStateRevision < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(expectedDrawStateRevision));
        }

        lock (_gate)
        {
            if (_drawStateRevision != expectedDrawStateRevision)
            {
                throw new RunConflictException("The displayed draw state is stale.");
            }

            if (_abandonedItemKeys.Remove(itemKey))
            {
                _drawStateRevision++;
            }
        }
    }

    public IReadOnlyList<ChallengeLedgerEntry> GetLedger()
    {
        lock (_gate)
        {
            return _ledger.ToArray();
        }
    }

    public IReadOnlyList<ItemKey> GetPriorCompletions()
    {
        lock (_gate)
        {
            return _priorCompletions.ToArray();
        }
    }

    public void UpdatePriorCompletions(IReadOnlyCollection<ItemKey> itemKeys, bool completed, long expectedDrawStateRevision)
    {
        lock (_gate)
        {
            if (_drawStateRevision != expectedDrawStateRevision)
                throw new RunConflictException("The displayed draw state is stale.");

            int previousCount = _priorCompletions.Count;
            if (completed)
                _priorCompletions.UnionWith(itemKeys.Where(key => !_runs.Values.Any(run => run.Item.Key == key
                    && run.Lifecycle is RunLifecycle.Active or RunLifecycle.Completed)));
            else
                _priorCompletions.ExceptWith(itemKeys);
            if (_priorCompletions.Count != previousCount)
                _drawStateRevision++;
        }
    }

    public IReadOnlyList<ItemKey> GetAbandonedItemKeys()
    {
        lock (_gate)
        {
            return _abandonedItemKeys.OrderBy(key => key.Value, StringComparer.Ordinal).ToArray();
        }
    }

    public void SynchronizeNextCommitAttempts(int participantCount, CancellationToken cancellationToken)
    {
        _commitBarrier = new Barrier(participantCount);
        _commitBarrierCancellationToken = cancellationToken;
    }

    public void PauseBeforeNextCommit()
    {
        lock (_commitPauseGate)
        {
            _pausedCommitReached = new ManualResetEventSlim();
            _allowPausedCommit = new ManualResetEventSlim();
            _pauseNextCommit = true;
        }
    }

    public bool WaitForPausedCommit() =>
        _pausedCommitReached?.Wait(TimeSpan.FromSeconds(5)) == true;

    public void ReleasePausedCommit() => _allowPausedCommit?.Set();

    public void PauseAfterNextLifecycleStateChange()
    {
        _lifecycleStateChangeReached = new ManualResetEventSlim();
        _allowLifecycleUpdate = new ManualResetEventSlim();
        _drawStateRequested = new ManualResetEventSlim();
    }

    public bool WaitForLifecycleStateChange() =>
        _lifecycleStateChangeReached?.Wait(TimeSpan.FromSeconds(5)) == true;

    public void ReleaseLifecycleStateChange() => _allowLifecycleUpdate?.Set();

    public bool WaitForDrawStateRequest() =>
        _drawStateRequested?.Wait(SynchronizationTimeout) == true;

    private RunSnapshot GetExpectedActiveRun(RunId runId, long expectedVersion)
    {
        ArgumentNullException.ThrowIfNull(runId);

        RunSnapshot existing = _runs[runId];
        if (existing.Version != expectedVersion)
        {
            throw new RunConflictException("The run version token is stale.");
        }

        if (existing.Lifecycle != RunLifecycle.Active)
        {
            throw new InvalidOperationException("Only active runs can be changed.");
        }

        return existing;
    }

    private void PauseAfterLifecycleStateChange()
    {
        _lifecycleStateChangeReached?.Set();
        WaitForRelease(_allowLifecycleUpdate, "lifecycle-state change");
    }

    private void PauseBeforeCommit()
    {
        ManualResetEventSlim? pausedCommitReached;
        ManualResetEventSlim? allowPausedCommit;
        lock (_commitPauseGate)
        {
            if (!_pauseNextCommit)
            {
                return;
            }

            _pauseNextCommit = false;
            pausedCommitReached = _pausedCommitReached;
            allowPausedCommit = _allowPausedCommit;
        }

        pausedCommitReached?.Set();
        WaitForRelease(allowPausedCommit, "paused commit");
    }

    private static void WaitForRelease(ManualResetEventSlim? release, string description)
    {
        if (release is not null && !release.Wait(SynchronizationTimeout))
        {
            throw new TimeoutException($"Timed out waiting to release the {description} test worker.");
        }
    }
}

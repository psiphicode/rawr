using System.Collections.ObjectModel;
using Rawr.Core.ChallengeItems;
using Rawr.Core.Randomization;
using Rawr.Core.Runs;
using Rawr.Core.Tests.TestDoubles;
using Xunit;

namespace Rawr.Core.Tests.Runs;

public sealed class RunCoordinatorTests
{
    private static readonly TimeSpan SynchronizationTimeout = TimeSpan.FromSeconds(5);

    [Fact]
    public void Confirm_commits_the_preview_as_a_pending_active_run()
    {
        ChallengeItem item = Item("weapon:100");
        var repository = new InMemoryRunRepository();
        RunCoordinator coordinator = Coordinator(repository, [item]);
        RunSnapshot preview = coordinator.Preview(new DrawRequest(PoolMode.WeaponsOnly));

        RunSnapshot run = coordinator.Confirm(preview);

        RunSnapshot active = Assert.IsType<RunSnapshot>(repository.GetActive());
        Assert.Equal(preview.Id, run.Id);
        Assert.Equal(preview.Audit, run.Audit);
        Assert.Equal(run, active);
        Assert.Equal(item.Key, active.Item.Key);
        Assert.Equal(RunLifecycle.Active, active.Lifecycle);
        Assert.Equal(RunBuildState.Pending, active.BuildState);
    }

    [Fact]
    public void Preview_reports_a_typed_no_eligible_items_failure()
    {
        var repository = new InMemoryRunRepository();
        RunCoordinator coordinator = Coordinator(repository, [Item("weapon:100")]);

        Assert.Throws<NoEligibleChallengeItemsException>(() =>
            coordinator.Preview(new DrawRequest(
                PoolMode.WeaponsOnly,
                statSelectionMode: StatSelectionMode.Require,
                selectedStat: PrimaryStat.Arcane)));
        Assert.Null(repository.GetActive());
    }

    [Fact]
    public void Retrying_a_failed_build_retains_the_committed_challenge_identity_and_audit()
    {
        var repository = new InMemoryRunRepository();
        RunCoordinator coordinator = Coordinator(repository, [Item("weapon:100")]);
        RunSnapshot committed = StartRun(coordinator);

        RunSnapshot failed = repository.UpdateBuildState(committed.Id, committed.Version, RunBuildState.Failed);
        RunSnapshot retried = repository.UpdateBuildState(failed.Id, failed.Version, RunBuildState.Staging);

        Assert.Equal(RunBuildState.Failed, failed.BuildState);
        Assert.Equal(RunBuildState.Staging, retried.BuildState);
        Assert.Equal(committed.Id, retried.Id);
        Assert.Equal(committed.Item, retried.Item);
        Assert.Equal(committed.Audit, retried.Audit);
    }

    [Fact]
    public void Build_state_allows_staging_then_ready()
    {
        var repository = new InMemoryRunRepository();
        RunCoordinator coordinator = Coordinator(repository, [Item("weapon:100")]);
        RunSnapshot committed = StartRun(coordinator);

        RunSnapshot staging = repository.UpdateBuildState(committed.Id, committed.Version, RunBuildState.Staging);
        RunSnapshot ready = repository.UpdateBuildState(staging.Id, staging.Version, RunBuildState.Ready);

        Assert.Equal(RunBuildState.Staging, staging.BuildState);
        Assert.Equal(RunBuildState.Ready, ready.BuildState);
    }

    [Fact]
    public void Complete_appends_the_item_to_the_completed_ledger()
    {
        var repository = new InMemoryRunRepository();
        RunCoordinator coordinator = Coordinator(repository, [Item("weapon:100")]);
        RunSnapshot committed = StartRun(coordinator);

        RunSnapshot completed = coordinator.Complete(committed.Id);

        ChallengeLedgerEntry entry = Assert.Single(repository.GetLedger());
        Assert.Equal(RunLifecycle.Completed, completed.Lifecycle);
        Assert.Equal(committed.Id, entry.RunId);
        Assert.Equal(committed.Item.Key, entry.ItemKey);
        Assert.Equal(RunLifecycle.Completed, entry.Lifecycle);
    }

    [Fact]
    public void Abandon_appends_the_item_to_the_skipped_ledger()
    {
        var repository = new InMemoryRunRepository();
        RunCoordinator coordinator = Coordinator(repository, [Item("weapon:100")]);
        RunSnapshot committed = StartRun(coordinator);

        RunSnapshot abandoned = coordinator.Abandon(committed.Id);

        ChallengeLedgerEntry entry = Assert.Single(repository.GetLedger());
        Assert.Equal(RunLifecycle.Abandoned, abandoned.Lifecycle);
        Assert.Equal(committed.Id, entry.RunId);
        Assert.Equal(committed.Item.Key, entry.ItemKey);
        Assert.Equal(RunLifecycle.Abandoned, entry.Lifecycle);
    }

    [Fact]
    public void Restoring_an_abandoned_item_removes_only_its_selected_skipped_marker()
    {
        ChallengeItem firstItem = Item("weapon:100");
        ChallengeItem secondItem = Item("weapon:200");
        var repository = new InMemoryRunRepository();
        RunCoordinator coordinator = Coordinator(repository, [firstItem, secondItem]);
        RunSnapshot first = StartRun(coordinator);
        coordinator.Abandon(first.Id);
        RunSnapshot second = StartRun(coordinator);
        coordinator.Abandon(second.Id);

        coordinator.RestoreAbandonedItem(first.Item.Key, repository.GetDrawState().Revision);

        Assert.Equal([second.Item.Key], repository.GetAbandonedItemKeys());
        Assert.Equal(2, repository.GetLedger().Count);
        Assert.Equal(RunLifecycle.Abandoned, repository.Get(first.Id).Lifecycle);
        Assert.Equal(first.Audit, repository.Get(first.Id).Audit);
    }

    [Fact]
    public void Stale_restore_cannot_remove_a_replacement_abandoned_marker()
    {
        ChallengeItem item = Item("weapon:100");
        var repository = new InMemoryRunRepository();
        RunCoordinator firstCoordinator = Coordinator(repository, [item]);
        RunCoordinator secondCoordinator = Coordinator(repository, [item]);
        RunSnapshot firstRun = StartRun(firstCoordinator);
        firstCoordinator.Abandon(firstRun.Id);
        RunDrawState displayedState = repository.GetDrawState();

        secondCoordinator.RestoreAbandonedItem(item.Key, displayedState.Revision);
        RunSnapshot replacementRun = StartRun(secondCoordinator);
        secondCoordinator.Abandon(replacementRun.Id);

        Assert.Throws<RunConflictException>(() =>
            firstCoordinator.RestoreAbandonedItem(item.Key, displayedState.Revision));
        Assert.Equal([item.Key], repository.GetAbandonedItemKeys());
        Assert.Equal(2, repository.GetLedger().Count);
        Assert.Equal(RunLifecycle.Abandoned, repository.Get(replacementRun.Id).Lifecycle);
    }

    [Fact]
    public void Completed_and_skipped_items_are_excluded_until_the_skipped_item_is_restored()
    {
        ChallengeItem firstItem = Item("weapon:100");
        ChallengeItem secondItem = Item("weapon:200");
        var repository = new InMemoryRunRepository();
        RunCoordinator coordinator = Coordinator(repository, [firstItem, secondItem]);
        RunSnapshot completed = StartRun(coordinator);
        coordinator.Complete(completed.Id);
        RunSnapshot abandoned = StartRun(coordinator);
        coordinator.Abandon(abandoned.Id);

        Assert.Throws<NoEligibleChallengeItemsException>(() =>
            coordinator.Preview(new DrawRequest(PoolMode.WeaponsOnly)));

        coordinator.RestoreAbandonedItem(abandoned.Item.Key, repository.GetDrawState().Revision);
        RunSnapshot restoredDraw = StartRun(coordinator);

        Assert.Equal(abandoned.Item.Key, restoredDraw.Item.Key);
    }

    [Fact]
    public async Task Concurrent_commits_that_observed_an_empty_active_slot_allow_exactly_one_success()
    {
        ChallengeItem item = Item("weapon:100");
        var repository = new InMemoryRunRepository();
        using var cancellation = new CancellationTokenSource();
        repository.SynchronizeNextCommitAttempts(2, cancellation.Token);
        RunCoordinator firstCoordinator = Coordinator(repository, [item]);
        RunCoordinator secondCoordinator = Coordinator(repository, [item]);

        var firstPreview = firstCoordinator.Preview(new DrawRequest(PoolMode.WeaponsOnly));
        var secondPreview = secondCoordinator.Preview(new DrawRequest(PoolMode.WeaponsOnly));
        Task<bool>[] attempts =
        [
            Task.Run(() => TryConfirm(firstCoordinator, firstPreview)),
            Task.Run(() => TryConfirm(secondCoordinator, secondPreview)),
        ];

        bool[] results = await AwaitConcurrentAttempts(cancellation, attempts);

        Assert.Equal(1, results.Count(succeeded => succeeded));
        Assert.NotNull(repository.GetActive());
    }

    [Fact]
    public async Task A_preview_started_during_completion_observes_the_completed_item_exclusion()
    {
        var repository = new InMemoryRunRepository();
        RunCoordinator coordinator = Coordinator(repository, [Item("weapon:100")]);
        RunSnapshot run = StartRun(coordinator);
        repository.PauseAfterNextLifecycleStateChange();

        var complete = Task.Run(() => coordinator.Complete(run.Id));
        Task<RunSnapshot> preview;
        try
        {
            Assert.True(repository.WaitForLifecycleStateChange());
            preview = Task.Run(() => coordinator.Preview(new DrawRequest(PoolMode.WeaponsOnly)));
            Assert.True(repository.WaitForDrawStateRequest());
            Assert.False(preview.IsCompleted);
        }
        finally
        {
            repository.ReleaseLifecycleStateChange();
        }

        await complete.WaitAsync(SynchronizationTimeout);
        await Assert.ThrowsAsync<NoEligibleChallengeItemsException>(() => preview.WaitAsync(SynchronizationTimeout));
    }

    [Fact]
    public void Stale_run_versions_are_rejected_when_updating_build_state()
    {
        var repository = new InMemoryRunRepository();
        RunCoordinator coordinator = Coordinator(repository, [Item("weapon:100")]);
        RunSnapshot committed = StartRun(coordinator);
        repository.UpdateBuildState(committed.Id, committed.Version, RunBuildState.Staging);

        Assert.Throws<RunConflictException>(() =>
            repository.UpdateBuildState(committed.Id, committed.Version, RunBuildState.Staging));
    }

    [Fact]
    public void Run_and_ledger_timestamps_must_be_utc()
    {
        var repository = new InMemoryRunRepository();
        RunSnapshot committed = StartRun(Coordinator(repository, [Item("weapon:100")]));
        DateTimeOffset nonUtc = new(2026, 8, 14, 15, 0, 0, TimeSpan.FromHours(1));

        Assert.Throws<ArgumentException>(() => new RunSnapshot(
            committed.Id,
            committed.Item,
            committed.Audit,
            committed.Lifecycle,
            committed.BuildState,
            nonUtc,
            committed.Version));
        Assert.Throws<ArgumentException>(() => new ChallengeLedgerEntry(
            committed.Id,
            committed.Item.Key,
            RunLifecycle.Completed,
            nonUtc));
    }

    [Fact]
    public void Commit_rejects_a_draw_that_became_completed_before_it_committed()
    {
        var repository = new InMemoryRunRepository();
        RunCoordinator coordinator = Coordinator(repository, [Item("weapon:100")]);
        RunSnapshot committed = StartRun(coordinator);
        RunDrawState drawState = repository.GetDrawState();
        coordinator.Complete(committed.Id);
        RunSnapshot staleDraw = StaleRun(committed);

        Assert.IsType<StaleRunDrawState>(repository.Commit(staleDraw, drawState.Revision));
    }

    [Fact]
    public void Commit_rejects_a_draw_that_became_abandoned_before_it_committed()
    {
        var repository = new InMemoryRunRepository();
        RunCoordinator coordinator = Coordinator(repository, [Item("weapon:100")]);
        RunSnapshot committed = StartRun(coordinator);
        RunDrawState drawState = repository.GetDrawState();
        coordinator.Abandon(committed.Id);
        RunSnapshot staleDraw = StaleRun(committed);

        Assert.IsType<StaleRunDrawState>(repository.Commit(staleDraw, drawState.Revision));
    }

    [Fact]
    public void Failed_completion_does_not_change_the_run_or_ledger()
    {
        var repository = new InMemoryRunRepository();
        RunSnapshot committed = StartRun(Coordinator(repository, [Item("weapon:100")]));
        DateTimeOffset nonUtc = new(2026, 8, 14, 15, 0, 0, TimeSpan.FromHours(1));

        Assert.Throws<ArgumentException>(() => repository.Complete(committed.Id, committed.Version, nonUtc));

        Assert.Equal(RunLifecycle.Active, repository.Get(committed.Id).Lifecycle);
        Assert.Empty(repository.GetLedger());
    }

    [Fact]
    public void Failed_abandonment_does_not_change_the_run_ledger_or_skipped_marker()
    {
        var repository = new InMemoryRunRepository();
        RunSnapshot committed = StartRun(Coordinator(repository, [Item("weapon:100")]));
        DateTimeOffset nonUtc = new(2026, 8, 14, 15, 0, 0, TimeSpan.FromHours(1));

        Assert.Throws<ArgumentException>(() => repository.Abandon(committed.Id, committed.Version, nonUtc));

        Assert.Equal(RunLifecycle.Active, repository.Get(committed.Id).Lifecycle);
        Assert.Empty(repository.GetLedger());
        Assert.Empty(repository.GetAbandonedItemKeys());
    }

    [Fact]
    public void Repository_rejects_operations_that_do_not_match_the_current_run_state()
    {
        var repository = new InMemoryRunRepository();
        RunSnapshot committed = StartRun(Coordinator(repository, [Item("weapon:100")]));
        DateTimeOffset utcNow = new(2026, 8, 14, 15, 0, 0, TimeSpan.Zero);

        Assert.Throws<InvalidOperationException>(() => repository.UpdateBuildState(
            committed.Id,
            committed.Version,
            RunBuildState.Ready));

        RunSnapshot completed = repository.Complete(committed.Id, committed.Version, utcNow);

        Assert.Throws<InvalidOperationException>(() => repository.UpdateBuildState(
            completed.Id,
            completed.Version,
            RunBuildState.Staging));
        Assert.Throws<InvalidOperationException>(() => repository.Complete(
            completed.Id,
            completed.Version,
            utcNow));
        Assert.Throws<InvalidOperationException>(() => repository.Abandon(
            completed.Id,
            completed.Version,
            utcNow));
    }

    [Fact]
    public void Run_rejects_an_audit_for_a_different_item()
    {
        ChallengeItem selectedItem = Item("weapon:100");
        ChallengeItem differentItem = Item("weapon:200");
        RunSnapshot committed = StartRun(Coordinator(new InMemoryRunRepository(), [selectedItem]));

        Assert.Throws<ArgumentException>(() => new RunSnapshot(
            new RunId(Guid.NewGuid()),
            differentItem,
            committed.Audit,
            RunLifecycle.Active,
            RunBuildState.Pending,
            committed.CreatedAtUtc,
            version: 0));
    }

    [Theory]
    [InlineData(RunLifecycle.Completed)]
    [InlineData(RunLifecycle.Abandoned)]
    public async Task Confirm_rejects_a_draw_that_became_ineligible_during_commit(RunLifecycle outcome)
    {
        var repository = new InMemoryRunRepository();
        RunCoordinator delayedCoordinator = Coordinator(repository, [Item("weapon:100")]);
        RunCoordinator otherCoordinator = Coordinator(repository, [Item("weapon:100")]);
        var preview = delayedCoordinator.Preview(new DrawRequest(PoolMode.WeaponsOnly));
        repository.PauseBeforeNextCommit();

        var delayedCommit = Task.Run(() => delayedCoordinator.Confirm(preview));
        try
        {
            Assert.True(repository.WaitForPausedCommit());
            RunSnapshot committed = StartRun(otherCoordinator);
            if (outcome == RunLifecycle.Completed)
                otherCoordinator.Complete(committed.Id);
            else
                otherCoordinator.Abandon(committed.Id);
        }
        finally
        {
            repository.ReleasePausedCommit();
        }

        await Assert.ThrowsAsync<RunConflictException>(() => delayedCommit.WaitAsync(SynchronizationTimeout));
        Assert.Equal(outcome, Assert.Single(repository.GetLedger()).Lifecycle);
        Assert.Null(repository.GetActive());
    }

    [Fact]
    public void Confirm_propagates_a_non_revision_commit_conflict()
    {
        var repository = new InMemoryRunRepository();
        RunCoordinator coordinator = Coordinator(repository, [Item("weapon:100")]);
        var preview = coordinator.Preview(new DrawRequest(PoolMode.WeaponsOnly));
        var first = coordinator.Confirm(preview);
        coordinator.Abandon(first.Id);
        coordinator.RestoreAbandonedItem(first.Item.Key, repository.GetDrawState().Revision);

        // The item is eligible again, but the original preview's run ID has already been used.
        RunConflictException conflict = Assert.Throws<RunConflictException>(() => coordinator.Confirm(preview));

        Assert.Contains("version token", conflict.Message);
        Assert.Null(repository.GetActive());
    }

    [Fact]
    public void Preview_does_not_consume_a_seed_when_an_active_run_rejects_the_request()
    {
        byte[] firstSeed = Seed();
        byte[] secondSeed = Enumerable.Repeat((byte)7, 32).ToArray();
        var seeds = new SequenceSeedSource(firstSeed, secondSeed);
        var repository = new InMemoryRunRepository();
        RunCoordinator coordinator = Coordinator(repository, [Item("weapon:100")], seeds);
        RunSnapshot active = StartRun(coordinator);

        Assert.Throws<RunConflictException>(() =>
            coordinator.Preview(new DrawRequest(PoolMode.WeaponsOnly)));
        Assert.Equal(1, seeds.RequestCount);

        coordinator.Abandon(active.Id);
        coordinator.RestoreAbandonedItem(active.Item.Key, repository.GetDrawState().Revision);
        RunSnapshot next = StartRun(coordinator);

        Assert.Equal(Convert.ToHexString(secondSeed).ToLowerInvariant(), next.Audit.SeedHex);
        Assert.Equal(2, seeds.RequestCount);
    }

    [Fact]
    public async Task Stale_commit_requires_explicit_reconfirmation_and_preserves_the_displayed_draw()
    {
        byte[] sharedSeed = Seed();
        string expectedSeed = Convert.ToHexString(sharedSeed).ToLowerInvariant();
        var repository = new InMemoryRunRepository();
        var items = new[] { Item("weapon:100"), Item("weapon:200") };
        RunCoordinator coordinator = Coordinator(repository, items, new SharedSeedSource(sharedSeed));
        var preview = coordinator.Preview(new DrawRequest(PoolMode.WeaponsOnly));
        var other = items.Single(item => item.Key != preview.Item.Key);
        repository.PauseBeforeNextCommit();

        var firstAttempt = Task.Run(() => coordinator.Confirm(preview));
        try
        {
            Assert.True(repository.WaitForPausedCommit());
            sharedSeed[0] = byte.MaxValue;
            repository.UpdatePriorCompletions([other.Key], true, repository.GetDrawState().Revision);
        }
        finally
        {
            repository.ReleasePausedCommit();
        }

        await Assert.ThrowsAsync<RunConflictException>(() => firstAttempt.WaitAsync(SynchronizationTimeout));
        Assert.Null(repository.GetActive());
        var committed = coordinator.Confirm(preview);
        Assert.Equal(preview.Id, committed.Id);
        Assert.Equal(preview.Item, committed.Item);
        Assert.Equal(preview.Audit, committed.Audit);
        Assert.Equal(expectedSeed, committed.Audit.SeedHex);
    }

    [Fact]
    public void Committed_run_result_rejects_a_null_run()
    {
        Assert.Throws<ArgumentNullException>(() => new RunCommitted(null!));
    }

    private static RunSnapshot StartRun(RunCoordinator coordinator) =>
        coordinator.Confirm(coordinator.Preview(new DrawRequest(PoolMode.WeaponsOnly)));

    private static bool TryConfirm(RunCoordinator coordinator, RunSnapshot preview)
    {
        try
        {
            coordinator.Confirm(preview);
            return true;
        }
        catch (RunConflictException)
        {
            return false;
        }
    }

    private static async Task<T[]> AwaitConcurrentAttempts<T>(
        CancellationTokenSource cancellation,
        params Task<T>[] attempts)
    {
        Task<T[]> allAttempts = Task.WhenAll(attempts);
        try
        {
            return await allAttempts.WaitAsync(SynchronizationTimeout);
        }
        catch (TimeoutException exception)
        {
            cancellation.Cancel();
            try
            {
                await allAttempts.WaitAsync(SynchronizationTimeout);
            }
            catch (TimeoutException cleanupException)
            {
                throw new TimeoutException(
                    "Concurrent Core test workers did not settle after cancellation.",
                    cleanupException);
            }

            throw new TimeoutException("Concurrent Core test workers did not complete in time.", exception);
        }
    }

    private static RunCoordinator Coordinator(
        InMemoryRunRepository repository,
        IReadOnlyList<ChallengeItem> items) =>
        Coordinator(repository, items, new FixedSeedSource(Seed()));

    private static RunCoordinator Coordinator(
        IRunRepository repository,
        IReadOnlyList<ChallengeItem> items,
        ISeedSource seedSource) =>
        new(
            repository,
            new ChallengeItemRandomizer(new TestCatalog(items)),
            seedSource,
            new FixedUtcClock(new DateTimeOffset(2026, 8, 14, 15, 0, 0, TimeSpan.Zero)));

    private static RunSnapshot StaleRun(RunSnapshot original) =>
        new(
            new RunId(Guid.NewGuid()),
            original.Item,
            original.Audit,
            RunLifecycle.Active,
            RunBuildState.Pending,
            original.CreatedAtUtc,
            version: 0);

    private static ChallengeItem Item(string key) =>
        new(new ItemKey(key), key, ChallengeItemKind.Weapon, "Straight Sword", [PrimaryStat.Strength]);

    private static byte[] Seed() => Enumerable.Range(0, 32).Select(value => (byte)value).ToArray();

    private sealed class TestCatalog : IChallengeItemCatalog
    {
        private readonly IReadOnlyDictionary<ItemKey, ChallengeItem> _itemsByKey;

        public TestCatalog(IReadOnlyList<ChallengeItem> items)
        {
            Version = new CatalogVersion("fixture-2026.08");
            Items = new ReadOnlyCollection<ChallengeItem>(items.ToArray());
            _itemsByKey = Items.ToDictionary(item => item.Key);
        }

        public CatalogVersion Version { get; }

        public IReadOnlyList<ChallengeItem> Items { get; }

        public ChallengeItem Get(ItemKey key) => _itemsByKey[key];
    }

    private sealed class SequenceSeedSource : ISeedSource
    {
        private readonly Queue<byte[]> _seeds;

        public SequenceSeedSource(params byte[][] seeds)
        {
            _seeds = new Queue<byte[]>(seeds.Select(seed => seed.ToArray()));
        }

        public int RequestCount { get; private set; }

        public byte[] GetSeed()
        {
            RequestCount++;
            return _seeds.Dequeue();
        }
    }

    private sealed class SharedSeedSource : ISeedSource
    {
        private readonly byte[] _seed;

        public SharedSeedSource(byte[] seed)
        {
            _seed = seed;
        }

        public byte[] GetSeed() => _seed;
    }
}

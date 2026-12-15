using Rawr.Core.ChallengeItems;
using Rawr.Core.Randomization;
using Rawr.Core.Runs;
using Rawr.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Rawr.Infrastructure.Tests.Persistence;

public sealed class SqliteRunRepositoryTests
{
    [Fact]
    public void Prior_completions_upgrade_existing_storage_and_can_be_removed_without_rewriting_run_history()
    {
        using var databaseFile = TemporaryDatabase.Create();
        var database = new RawrDatabase(databaseFile.Path);
        var repository = new SqliteRunRepository(database);
        var first = Assert.IsType<RunCommitted>(repository.Commit(CanonicalJsonTests.Snapshot().WithVersion(0), 0)).Run;
        repository.Abandon(first.Id, first.Version, DateTimeOffset.UtcNow);
        using (var connection = database.OpenConnection())
        using (var command = connection.CreateCommand())
        {
            command.CommandText = "DROP TABLE prior_completions; UPDATE schema_info SET version = 2;";
            command.ExecuteNonQuery();
        }

        repository = new SqliteRunRepository(database);
        var available = new ItemKey("weapon:200");
        var before = repository.GetDrawState();
        repository.UpdatePriorCompletions([first.Item.Key, available], true, before.Revision);
        Assert.Throws<RunConflictException>(() => repository.UpdatePriorCompletions([available], false, before.Revision));

        repository = new SqliteRunRepository(database);
        var after = repository.GetDrawState();
        Assert.Equal(2, after.CompletedItemKeys.Count);
        Assert.Empty(after.AbandonedItemKeys);
        Assert.Equal(2, repository.GetPriorCompletions().Count);
        repository.UpdatePriorCompletions([first.Item.Key, available], false, after.Revision);

        var restored = repository.GetDrawState();
        Assert.Empty(restored.CompletedItemKeys);
        Assert.Equal(first.Item.Key, Assert.Single(restored.AbandonedItemKeys));
        Assert.Equal(RunLifecycle.Abandoned, Assert.Single(repository.GetLedger()).Lifecycle);
    }

    [Fact]
    public void Victory_condition_is_persisted_editable_after_failure_and_locked_when_prepared()
    {
        using var databaseFile = TemporaryDatabase.Create();
        using var repository = new RepositoryScope(databaseFile.Path);
        var run = Assert.IsType<RunCommitted>(repository.Value.Commit(CanonicalJsonTests.Snapshot().WithVersion(0), 0)).Run;
        var changed = repository.Value.UpdateVictoryCondition(run.Id, run.Version, VictoryCondition.TwoGods);
        Assert.Equal(VictoryCondition.TwoGods, repository.Value.Get(run.Id).VictoryCondition);
        Assert.Equal(CanonicalJson.SerializeDrawAudit(run.Audit), CanonicalJson.SerializeDrawAudit(changed.Audit));
        Assert.Throws<RunConflictException>(() => repository.Value.UpdateVictoryCondition(run.Id, run.Version, VictoryCondition.AnyPercent));
        var staging = repository.Value.UpdateBuildState(run.Id, changed.Version, RunBuildState.Staging);
        Assert.Throws<RunConflictException>(() => repository.Value.UpdateVictoryCondition(run.Id, staging.Version, VictoryCondition.AnyPercent));
        var failed = repository.Value.UpdateBuildState(run.Id, staging.Version, RunBuildState.Failed);
        changed = repository.Value.UpdateVictoryCondition(run.Id, failed.Version, VictoryCondition.AllRemembrances);
        staging = repository.Value.UpdateBuildState(run.Id, changed.Version, RunBuildState.Staging);
        var ready = repository.Value.UpdateBuildState(run.Id, staging.Version, RunBuildState.Ready);
        Assert.Throws<RunConflictException>(() => repository.Value.UpdateVictoryCondition(run.Id, ready.Version, VictoryCondition.AnyPercent));
        Assert.Equal(VictoryCondition.AllRemembrances, repository.Value.Get(run.Id).VictoryCondition);
    }

    private static readonly TimeSpan SynchronizationTimeout = TimeSpan.FromSeconds(5);

    [Fact]
    public void Supporting_weapon_survives_reopen_and_terminal_updates_without_a_second_ledger_entry()
    {
        using var databaseFile = TemporaryDatabase.Create();
        var item = new ChallengeItem(new ItemKey("ashOfWar:21000"), "Storm Blade", ChallengeItemKind.AshOfWar, "Ash of war", []);
        var audit = new DrawAudit(HmacCounterRandom.AlgorithmId, new string('0', 64), new CatalogVersion("ash"),
            new DrawRequest(PoolMode.AshesOfWarOnly), CanonicalPoolHasher.ComputeHash([item]), item.Key, 0);
        var source = new RunSnapshot(RunId.New(), item, audit, RunLifecycle.Active, RunBuildState.Pending,
            DateTimeOffset.UtcNow, 0, new StartingWeapon(2000000, "Longsword", "Straight swords"));
        using (var repository = new RepositoryScope(databaseFile.Path))
            Assert.IsType<RunCommitted>(repository.Value.Commit(source, 0));
        using var reopened = new RepositoryScope(databaseFile.Path);
        var restored = reopened.Value.Get(source.Id);
        Assert.Equal(source.StartingWeapon, restored.StartingWeapon);
        var completed = reopened.Value.Complete(restored.Id, restored.Version, DateTimeOffset.UtcNow);
        Assert.Equal(source.StartingWeapon, completed.StartingWeapon);
        Assert.Equal(item.Key, Assert.Single(reopened.Value.GetLedger()).ItemKey);
    }

    [Fact]
    public void Commit_reloads_an_equal_immutable_snapshot_after_every_connection_is_closed()
    {
        using var databaseFile = TemporaryDatabase.Create();
        RunSnapshot committed;
        using (var repository = new RepositoryScope(databaseFile.Path))
        {
            RunSnapshot requested = CanonicalJsonTests.Snapshot().WithVersion(0);
            committed = Assert.IsType<RunCommitted>(repository.Value.Commit(requested, expectedDrawStateRevision: 0)).Run;
            Assert.Equal(1, repository.Value.GetDrawState().Revision);
        }

        using var reopened = new RepositoryScope(databaseFile.Path);
        RunSnapshot persisted = reopened.Value.Get(committed.Id);
        AssertRunValueEqual(committed, persisted);
        Assert.Equal(committed.Id, reopened.Value.GetActive()?.Id);
    }

    [Fact]
    public void Commit_enforces_one_active_run_and_stale_draw_state()
    {
        using var databaseFile = TemporaryDatabase.Create();
        using var repository = new RepositoryScope(databaseFile.Path);
        RunSnapshot first = CanonicalJsonTests.Snapshot().WithVersion(0);
        RunSnapshot second = NewSnapshot("22222222-2222-2222-2222-222222222222", "weapon:200");

        Assert.IsType<RunCommitted>(repository.Value.Commit(first, 0));
        Assert.IsType<StaleRunDrawState>(repository.Value.Commit(second, 0));
        Assert.Throws<RunConflictException>(() => repository.Value.Commit(second, 1));
    }

    [Fact]
    public void Commit_returns_stale_draw_state_before_validating_a_stale_requested_shape()
    {
        using var databaseFile = TemporaryDatabase.Create();
        using var repository = new RepositoryScope(databaseFile.Path);
        RunSnapshot committed = Assert.IsType<RunCommitted>(repository.Value.Commit(CanonicalJsonTests.Snapshot().WithVersion(0), 0)).Run;
        RunSnapshot invalidRequest = committed.Complete().WithVersion(0);

        Assert.IsType<StaleRunDrawState>(repository.Value.Commit(invalidRequest, expectedDrawStateRevision: 0));
    }

    [Fact]
    public void Build_state_uses_optimistic_concurrency_without_changing_draw_eligibility()
    {
        using var databaseFile = TemporaryDatabase.Create();
        using var repository = new RepositoryScope(databaseFile.Path);
        RunSnapshot committed = Assert.IsType<RunCommitted>(repository.Value.Commit(CanonicalJsonTests.Snapshot().WithVersion(0), 0)).Run;

        RunSnapshot staged = repository.Value.UpdateBuildState(committed.Id, committed.Version, RunBuildState.Staging);

        Assert.Equal(RunBuildState.Staging, staged.BuildState);
        Assert.Equal(committed.Id, staged.Id);
        Assert.Equal(CanonicalJson.SerializeDrawAudit(committed.Audit), CanonicalJson.SerializeDrawAudit(staged.Audit));
        Assert.Equal(1, repository.Value.GetDrawState().Revision);
        Assert.Throws<RunConflictException>(() => repository.Value.UpdateBuildState(committed.Id, committed.Version, RunBuildState.Staging));
    }

    [Fact]
    public void Completion_persists_terminal_snapshot_ledger_and_exclusion_together()
    {
        using var databaseFile = TemporaryDatabase.Create();
        using var repository = new RepositoryScope(databaseFile.Path);
        RunSnapshot committed = Assert.IsType<RunCommitted>(repository.Value.Commit(CanonicalJsonTests.Snapshot().WithVersion(0), 0)).Run;
        DateTimeOffset completedAt = new(2026, 8, 14, 16, 0, 0, TimeSpan.Zero);

        RunSnapshot completed = repository.Value.Complete(committed.Id, committed.Version, completedAt);

        Assert.Equal(RunLifecycle.Completed, completed.Lifecycle);
        Assert.Equal(2, repository.Value.GetDrawState().Revision);
        ChallengeLedgerEntry ledger = Assert.Single(repository.Value.GetLedger());
        Assert.Equal(completed.Id, ledger.RunId);
        Assert.Equal(RunLifecycle.Completed, ledger.Lifecycle);
        Assert.Equal(completedAt, ledger.OccurredAtUtc);
        Assert.Empty(repository.Value.GetAbandonedItemKeys());
        Assert.Equal(2L, ScalarInt64(databaseFile.Path, "SELECT COUNT(*) FROM run_events;"));
        Assert.Equal(CanonicalJson.SerializeRunSnapshot(committed), ScalarString(databaseFile.Path, "SELECT snapshot_json FROM run_events WHERE lifecycle = 'committed';"));
        Assert.Equal(CanonicalJson.SerializeRunSnapshot(completed), ScalarString(databaseFile.Path, "SELECT snapshot_json FROM run_events WHERE lifecycle = 'completed';"));
    }

    [Fact]
    public void Abandonment_and_restore_change_only_the_current_skipped_exclusion_marker()
    {
        using var databaseFile = TemporaryDatabase.Create();
        using var repository = new RepositoryScope(databaseFile.Path);
        RunSnapshot committed = Assert.IsType<RunCommitted>(repository.Value.Commit(CanonicalJsonTests.Snapshot().WithVersion(0), 0)).Run;
        RunSnapshot abandoned = repository.Value.Abandon(committed.Id, committed.Version, new DateTimeOffset(2026, 8, 14, 16, 0, 0, TimeSpan.Zero));

        Assert.Equal([abandoned.Item.Key], repository.Value.GetAbandonedItemKeys());
        repository.Value.RestoreAbandonedItem(abandoned.Item.Key, repository.Value.GetDrawState().Revision);

        Assert.Empty(repository.Value.GetAbandonedItemKeys());
        Assert.Equal(RunLifecycle.Abandoned, repository.Value.Get(abandoned.Id).Lifecycle);
        Assert.Equal(RunLifecycle.Abandoned, Assert.Single(repository.Value.GetLedger()).Lifecycle);
        Assert.Equal(3, repository.Value.GetDrawState().Revision);
    }

    [Fact]
    public void Stale_restore_from_another_repository_cannot_remove_a_replacement_marker()
    {
        using var databaseFile = TemporaryDatabase.Create();
        using var first = new RepositoryScope(databaseFile.Path);
        using var second = new RepositoryScope(databaseFile.Path);
        RunSnapshot initial = Assert.IsType<RunCommitted>(first.Value.Commit(CanonicalJsonTests.Snapshot().WithVersion(0), 0)).Run;
        first.Value.Abandon(initial.Id, initial.Version, new DateTimeOffset(2026, 8, 14, 16, 0, 0, TimeSpan.Zero));
        RunDrawState displayedState = first.Value.GetDrawState();

        second.Value.RestoreAbandonedItem(initial.Item.Key, displayedState.Revision);
        RunSnapshot replacement = Assert.IsType<RunCommitted>(second.Value.Commit(NewSnapshot("22222222-2222-2222-2222-222222222222", initial.Item.Key.Value), displayedState.Revision + 1)).Run;
        second.Value.Abandon(replacement.Id, replacement.Version, new DateTimeOffset(2026, 8, 14, 17, 0, 0, TimeSpan.Zero));

        Assert.Throws<RunConflictException>(() =>
            first.Value.RestoreAbandonedItem(initial.Item.Key, displayedState.Revision));
        Assert.Equal([initial.Item.Key], first.Value.GetAbandonedItemKeys());
        Assert.Equal(2, first.Value.GetLedger().Count);
        Assert.Equal(RunLifecycle.Abandoned, first.Value.Get(replacement.Id).Lifecycle);
    }

    [Fact]
    public void Locked_write_is_translated_to_a_typed_storage_failure_without_a_five_second_wait()
    {
        using var databaseFile = TemporaryDatabase.Create();
        var database = new RawrDatabase(databaseFile.Path, busyTimeoutSeconds: 1);
        var repository = new SqliteRunRepository(database);
        using SqliteConnection blocker = database.OpenConnection();
        using (SqliteCommand begin = blocker.CreateCommand())
        {
            begin.CommandText = "BEGIN IMMEDIATE;";
            begin.ExecuteNonQuery();
        }

        RunStorageException failure = Assert.Throws<RunStorageException>(() =>
            repository.Commit(CanonicalJsonTests.Snapshot().WithVersion(0), 0));

        SqliteException inner = Assert.IsType<SqliteException>(failure.InnerException);
        Assert.Contains(inner.SqliteErrorCode, new[] { 5, 6 });
    }

    [Fact]
    public void Run_id_collision_remains_an_unexpected_sqlite_constraint_failure()
    {
        using var databaseFile = TemporaryDatabase.Create();
        using var repository = new RepositoryScope(databaseFile.Path);
        RunSnapshot first = Assert.IsType<RunCommitted>(repository.Value.Commit(CanonicalJsonTests.Snapshot().WithVersion(0), 0)).Run;
        repository.Value.Abandon(first.Id, first.Version, new DateTimeOffset(2026, 8, 14, 16, 0, 0, TimeSpan.Zero));

        SqliteException failure = Assert.Throws<SqliteException>(() =>
            repository.Value.Commit(CanonicalJsonTests.Snapshot().WithVersion(0), 2));

        Assert.Equal(19, failure.SqliteErrorCode);
    }

    [Fact]
    public void Duplicate_terminal_ledger_constraint_remains_unexpected_and_rolls_back_the_transition()
    {
        using var databaseFile = TemporaryDatabase.Create();
        using var repository = new RepositoryScope(databaseFile.Path);
        RunSnapshot committed = Assert.IsType<RunCommitted>(repository.Value.Commit(CanonicalJsonTests.Snapshot().WithVersion(0), 0)).Run;
        ExecuteNonQuery(
            databaseFile.Path,
            "INSERT INTO challenge_ledger (run_id, challenge_key, lifecycle, occurred_at_utc) VALUES ($runId, $challengeKey, 'completed', '2026-08-14T16:00:00.0000000+00:00');",
            ("$runId", committed.Id.Value.ToString("D")),
            ("$challengeKey", committed.Item.Key.Value));

        SqliteException failure = Assert.Throws<SqliteException>(() =>
            repository.Value.Complete(
                committed.Id,
                committed.Version,
                new DateTimeOffset(2026, 8, 14, 17, 0, 0, TimeSpan.Zero)));

        Assert.Equal(19, failure.SqliteErrorCode);
        Assert.Equal(RunLifecycle.Active, repository.Value.Get(committed.Id).Lifecycle);
        Assert.Equal(1L, ScalarInt64(databaseFile.Path, "SELECT COUNT(*) FROM run_events;"));
    }

    [Fact]
    public void Abandonment_of_a_previously_abandoned_key_keeps_the_current_marker_idempotent()
    {
        using var databaseFile = TemporaryDatabase.Create();
        using var repository = new RepositoryScope(databaseFile.Path);
        RunSnapshot first = Assert.IsType<RunCommitted>(repository.Value.Commit(CanonicalJsonTests.Snapshot().WithVersion(0), 0)).Run;
        repository.Value.Abandon(first.Id, first.Version, new DateTimeOffset(2026, 8, 14, 16, 0, 0, TimeSpan.Zero));
        RunSnapshot second = Assert.IsType<RunCommitted>(repository.Value.Commit(NewSnapshot("22222222-2222-2222-2222-222222222222", first.Item.Key.Value), 2)).Run;

        repository.Value.Abandon(second.Id, second.Version, new DateTimeOffset(2026, 8, 14, 17, 0, 0, TimeSpan.Zero));

        Assert.Equal([first.Item.Key], repository.Value.GetAbandonedItemKeys());
        Assert.Equal(2, repository.Value.GetLedger().Count);
        Assert.Equal(4, repository.Value.GetDrawState().Revision);
    }

    [Fact]
    public void Read_rejects_a_row_whose_indexed_run_id_differs_from_its_snapshot()
    {
        using var databaseFile = TemporaryDatabase.Create();
        using var repository = new RepositoryScope(databaseFile.Path);
        RunSnapshot committed = Assert.IsType<RunCommitted>(repository.Value.Commit(CanonicalJsonTests.Snapshot().WithVersion(0), 0)).Run;
        string corrupted = CanonicalJson.SerializeRunSnapshot(committed).Replace(committed.Id.Value.ToString("D"), "33333333-3333-3333-3333-333333333333", StringComparison.Ordinal);

        ExecuteNonQuery(databaseFile.Path, "UPDATE runs SET snapshot_json = $snapshot WHERE run_id = $runId;", ("$snapshot", corrupted), ("$runId", committed.Id.Value.ToString("D")));

        Assert.Throws<InvalidOperationException>(() => repository.Value.Get(committed.Id));
    }

    [Fact]
    public void Lifecycle_operations_reject_stale_versions_and_terminal_operation_shapes()
    {
        using var databaseFile = TemporaryDatabase.Create();
        using var repository = new RepositoryScope(databaseFile.Path);
        RunSnapshot committed = Assert.IsType<RunCommitted>(repository.Value.Commit(CanonicalJsonTests.Snapshot().WithVersion(0), 0)).Run;
        RunSnapshot staged = repository.Value.UpdateBuildState(committed.Id, committed.Version, RunBuildState.Staging);

        Assert.Throws<RunConflictException>(() => repository.Value.Complete(committed.Id, committed.Version, new DateTimeOffset(2026, 8, 14, 16, 0, 0, TimeSpan.Zero)));
        RunSnapshot completed = repository.Value.Complete(staged.Id, staged.Version, new DateTimeOffset(2026, 8, 14, 16, 0, 0, TimeSpan.Zero));
        Assert.Throws<InvalidOperationException>(() => repository.Value.Complete(completed.Id, completed.Version, new DateTimeOffset(2026, 8, 14, 16, 0, 0, TimeSpan.Zero)));
        Assert.Throws<InvalidOperationException>(() => repository.Value.Abandon(completed.Id, completed.Version, new DateTimeOffset(2026, 8, 14, 16, 0, 0, TimeSpan.Zero)));
    }

    [Fact]
    public async Task Concurrent_repositories_with_the_same_draw_revision_commit_exactly_one_run()
    {
        using var databaseFile = TemporaryDatabase.Create();
        using var first = new RepositoryScope(databaseFile.Path);
        using var second = new RepositoryScope(databaseFile.Path);
        Assert.Equal(0, first.Value.GetDrawState().Revision);
        Assert.Equal(0, second.Value.GetDrawState().Revision);
        using var gate = new Barrier(2);
        using var cancellation = new CancellationTokenSource();

        Task<RunCommitResult> firstAttempt = Task.Run(() => CommitAfterGate(first.Value, CanonicalJsonTests.Snapshot().WithVersion(0), 0, gate, cancellation.Token));
        Task<RunCommitResult> secondAttempt = Task.Run(() => CommitAfterGate(second.Value, NewSnapshot("22222222-2222-2222-2222-222222222222", "weapon:200"), 0, gate, cancellation.Token));
        RunCommitResult[] results = await AwaitConcurrentAttempts(databaseFile, cancellation, firstAttempt, secondAttempt);

        Assert.Single(results.OfType<RunCommitted>());
        Assert.Single(results.OfType<StaleRunDrawState>());
        Assert.Equal(1L, ScalarInt64(databaseFile.Path, "SELECT COUNT(*) FROM runs;"));
        Assert.Equal(1L, ScalarInt64(databaseFile.Path, "SELECT COUNT(*) FROM run_events;"));
        Assert.Equal(0L, ScalarInt64(databaseFile.Path, "SELECT COUNT(*) FROM challenge_ledger;"));
        Assert.Equal(1, first.Value.GetDrawState().Revision);
        Assert.NotNull(second.Value.GetActive());
    }

    [Fact]
    public async Task Concurrent_repositories_with_the_same_version_apply_exactly_one_abandonment_atomically()
    {
        using var databaseFile = TemporaryDatabase.Create();
        using var first = new RepositoryScope(databaseFile.Path);
        using var second = new RepositoryScope(databaseFile.Path);
        RunSnapshot committed = Assert.IsType<RunCommitted>(first.Value.Commit(CanonicalJsonTests.Snapshot().WithVersion(0), 0)).Run;
        Assert.Equal(committed.Version, second.Value.Get(committed.Id).Version);
        using var gate = new Barrier(2);
        using var cancellation = new CancellationTokenSource();

        Task<Exception?> firstAttempt = Task.Run(() => AbandonAfterGate(first.Value, committed, gate, cancellation.Token));
        Task<Exception?> secondAttempt = Task.Run(() => AbandonAfterGate(second.Value, committed, gate, cancellation.Token));
        Exception?[] results = await AwaitConcurrentAttempts(databaseFile, cancellation, firstAttempt, secondAttempt);

        Assert.Single(results, result => result is null);
        Assert.Single(results.OfType<RunConflictException>());
        Assert.Equal(RunLifecycle.Abandoned, first.Value.Get(committed.Id).Lifecycle);
        Assert.Equal(2L, ScalarInt64(databaseFile.Path, "SELECT COUNT(*) FROM run_events;"));
        Assert.Equal(1L, ScalarInt64(databaseFile.Path, "SELECT COUNT(*) FROM challenge_ledger;"));
        Assert.Equal(1L, ScalarInt64(databaseFile.Path, "SELECT COUNT(*) FROM abandoned_items;"));
        Assert.Equal(2, second.Value.GetDrawState().Revision);
        Assert.Single(first.Value.GetLedger());
        Assert.Single(second.Value.GetAbandonedItemKeys());
    }

    [Fact]
    public async Task Concurrent_repositories_with_the_same_version_apply_exactly_one_build_update()
    {
        using var databaseFile = TemporaryDatabase.Create();
        using var first = new RepositoryScope(databaseFile.Path);
        using var second = new RepositoryScope(databaseFile.Path);
        RunSnapshot committed = Assert.IsType<RunCommitted>(first.Value.Commit(CanonicalJsonTests.Snapshot().WithVersion(0), 0)).Run;
        Assert.Equal(committed.Version, second.Value.Get(committed.Id).Version);
        using var gate = new Barrier(2);
        using var cancellation = new CancellationTokenSource();

        Task<Exception?> firstAttempt = Task.Run(() => StageAfterGate(first.Value, committed, gate, cancellation.Token));
        Task<Exception?> secondAttempt = Task.Run(() => StageAfterGate(second.Value, committed, gate, cancellation.Token));
        Exception?[] results = await AwaitConcurrentAttempts(databaseFile, cancellation, firstAttempt, secondAttempt);

        Assert.Single(results, result => result is null);
        Assert.Single(results.OfType<RunConflictException>());
        RunSnapshot staged = first.Value.Get(committed.Id);
        Assert.Equal(RunBuildState.Staging, staged.BuildState);
        Assert.Equal(committed.Version + 1, staged.Version);
        Assert.Equal(1, second.Value.GetDrawState().Revision);
        Assert.Equal(1L, ScalarInt64(databaseFile.Path, "SELECT COUNT(*) FROM runs;"));
        Assert.Equal(1L, ScalarInt64(databaseFile.Path, "SELECT COUNT(*) FROM run_events;"));
    }

    [Fact]
    public void Failed_build_can_retry_to_staging_and_illegal_named_transitions_leave_state_unchanged()
    {
        using var databaseFile = TemporaryDatabase.Create();
        using var repository = new RepositoryScope(databaseFile.Path);
        RunSnapshot committed = Assert.IsType<RunCommitted>(repository.Value.Commit(CanonicalJsonTests.Snapshot().WithVersion(0), 0)).Run;

        Assert.Throws<InvalidOperationException>(() => repository.Value.UpdateBuildState(committed.Id, committed.Version, RunBuildState.Ready));
        AssertStateUnchanged(databaseFile.Path, repository.Value, committed, revision: 1, eventCount: 1, ledgerCount: 0, markerCount: 0);
        RunSnapshot failed = repository.Value.UpdateBuildState(committed.Id, committed.Version, RunBuildState.Failed);
        RunSnapshot retried = repository.Value.UpdateBuildState(failed.Id, failed.Version, RunBuildState.Staging);

        Assert.Equal(RunBuildState.Staging, retried.BuildState);
        Assert.Equal(committed.Id, retried.Id);
        Assert.Equal(CanonicalJson.SerializeDrawAudit(committed.Audit), CanonicalJson.SerializeDrawAudit(retried.Audit));
        Assert.Equal(1, repository.Value.GetDrawState().Revision);
    }

    [Fact]
    public void Terminal_event_abort_rolls_back_the_snapshot_and_draw_state()
    {
        using var databaseFile = TemporaryDatabase.Create();
        using var repository = new RepositoryScope(databaseFile.Path);
        RunSnapshot committed = Assert.IsType<RunCommitted>(repository.Value.Commit(CanonicalJsonTests.Snapshot().WithVersion(0), 0)).Run;
        ExecuteNonQuery(databaseFile.Path, "CREATE TRIGGER abort_terminal_event BEFORE INSERT ON run_events WHEN NEW.lifecycle = 'completed' BEGIN SELECT RAISE(ABORT, 'event abort'); END;");

        Assert.Throws<SqliteException>(() => repository.Value.Complete(committed.Id, committed.Version, new DateTimeOffset(2026, 8, 14, 16, 0, 0, TimeSpan.Zero)));

        AssertStateUnchanged(databaseFile.Path, repository.Value, committed, revision: 1, eventCount: 1, ledgerCount: 0, markerCount: 0);
    }

    [Fact]
    public void Ledger_abort_rolls_back_the_terminal_snapshot_event_marker_and_draw_state()
    {
        using var databaseFile = TemporaryDatabase.Create();
        using var repository = new RepositoryScope(databaseFile.Path);
        RunSnapshot committed = Assert.IsType<RunCommitted>(repository.Value.Commit(CanonicalJsonTests.Snapshot().WithVersion(0), 0)).Run;
        ExecuteNonQuery(databaseFile.Path, "CREATE TRIGGER abort_ledger BEFORE INSERT ON challenge_ledger BEGIN SELECT RAISE(ABORT, 'ledger abort'); END;");

        Assert.Throws<SqliteException>(() => repository.Value.Abandon(committed.Id, committed.Version, new DateTimeOffset(2026, 8, 14, 16, 0, 0, TimeSpan.Zero)));

        AssertStateUnchanged(databaseFile.Path, repository.Value, committed, revision: 1, eventCount: 1, ledgerCount: 0, markerCount: 0);
    }

    [Fact]
    public void Draw_state_abort_after_marker_write_rolls_back_the_complete_abandonment()
    {
        using var databaseFile = TemporaryDatabase.Create();
        using var repository = new RepositoryScope(databaseFile.Path);
        RunSnapshot committed = Assert.IsType<RunCommitted>(repository.Value.Commit(CanonicalJsonTests.Snapshot().WithVersion(0), 0)).Run;
        ExecuteNonQuery(databaseFile.Path, "CREATE TRIGGER abort_draw_state BEFORE UPDATE ON draw_state WHEN EXISTS (SELECT 1 FROM abandoned_items WHERE challenge_key = 'weapon:100') BEGIN SELECT RAISE(ABORT, 'draw state abort'); END;");

        Assert.Throws<SqliteException>(() => repository.Value.Abandon(committed.Id, committed.Version, new DateTimeOffset(2026, 8, 14, 16, 0, 0, TimeSpan.Zero)));

        AssertStateUnchanged(databaseFile.Path, repository.Value, committed, revision: 1, eventCount: 1, ledgerCount: 0, markerCount: 0);
    }

    [Theory]
    [InlineData("challenge_key", "weapon:tampered")]
    [InlineData("lifecycle", "abandoned")]
    [InlineData("occurred_at_utc", "2026-08-14T17:00:00.0000000+00:00")]
    public void Corrupt_ledger_columns_are_rejected_before_they_change_draw_eligibility(string column, string value)
    {
        using var databaseFile = TemporaryDatabase.Create();
        using var repository = new RepositoryScope(databaseFile.Path);
        RunSnapshot committed = Assert.IsType<RunCommitted>(repository.Value.Commit(CanonicalJsonTests.Snapshot().WithVersion(0), 0)).Run;
        repository.Value.Complete(committed.Id, committed.Version, new DateTimeOffset(2026, 8, 14, 16, 0, 0, TimeSpan.Zero));
        ExecuteNonQuery(databaseFile.Path, $"UPDATE challenge_ledger SET {column} = $value;", ("$value", value));

        Assert.Throws<InvalidOperationException>(() => repository.Value.GetLedger());
        Assert.Throws<InvalidOperationException>(() => repository.Value.GetDrawState());
    }

    [Fact]
    public void Corrupt_ledger_run_id_is_rejected_before_it_changes_draw_eligibility()
    {
        using var databaseFile = TemporaryDatabase.Create();
        using var repository = new RepositoryScope(databaseFile.Path);
        RunSnapshot completedSource = Assert.IsType<RunCommitted>(repository.Value.Commit(CanonicalJsonTests.Snapshot().WithVersion(0), 0)).Run;
        repository.Value.Complete(completedSource.Id, completedSource.Version, new DateTimeOffset(2026, 8, 14, 16, 0, 0, TimeSpan.Zero));
        RunSnapshot unrelatedActive = Assert.IsType<RunCommitted>(repository.Value.Commit(NewSnapshot("22222222-2222-2222-2222-222222222222", "weapon:200"), 2)).Run;
        ExecuteNonQuery(databaseFile.Path, "UPDATE challenge_ledger SET run_id = $runId;", ("$runId", unrelatedActive.Id.Value.ToString("D")));

        Assert.Throws<InvalidOperationException>(() => repository.Value.GetLedger());
        Assert.Throws<InvalidOperationException>(() => repository.Value.GetDrawState());
    }

    [Theory]
    [InlineData(RunLifecycle.Completed)]
    [InlineData(RunLifecycle.Abandoned)]
    public void Missing_terminal_ledger_row_is_rejected_before_it_changes_draw_eligibility(RunLifecycle lifecycle)
    {
        using var databaseFile = TemporaryDatabase.Create();
        using var repository = new RepositoryScope(databaseFile.Path);
        RunSnapshot committed = Assert.IsType<RunCommitted>(repository.Value.Commit(CanonicalJsonTests.Snapshot().WithVersion(0), 0)).Run;
        DateTimeOffset occurredAt = new(2026, 8, 14, 16, 0, 0, TimeSpan.Zero);
        _ = lifecycle == RunLifecycle.Completed
            ? repository.Value.Complete(committed.Id, committed.Version, occurredAt)
            : repository.Value.Abandon(committed.Id, committed.Version, occurredAt);
        ExecuteNonQuery(databaseFile.Path, "DELETE FROM challenge_ledger WHERE run_id = $runId;", ("$runId", committed.Id.Value.ToString("D")));

        InvalidOperationException ledgerFailure = Assert.Throws<InvalidOperationException>(() => repository.Value.GetLedger());
        InvalidOperationException drawStateFailure = Assert.Throws<InvalidOperationException>(() => repository.Value.GetDrawState());

        Assert.Contains("ledger", ledgerFailure.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("ledger", drawStateFailure.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Malformed_persisted_audit_is_rejected_during_run_reconstruction()
    {
        using var databaseFile = TemporaryDatabase.Create();
        using var repository = new RepositoryScope(databaseFile.Path);
        RunSnapshot committed = Assert.IsType<RunCommitted>(repository.Value.Commit(CanonicalJsonTests.Snapshot().WithVersion(0), 0)).Run;
        ExecuteNonQuery(
            databaseFile.Path,
            "UPDATE runs SET audit_json = REPLACE(audit_json, 'hmac-sha256-rejection-v1', 'wrong-algorithm');");

        ArgumentException failure = Assert.Throws<ArgumentException>(() => repository.Value.Get(committed.Id));

        Assert.Contains("algorithm", failure.Message, StringComparison.OrdinalIgnoreCase);
    }

    private static RunSnapshot NewSnapshot(string id, string itemKey)
    {
        RunSnapshot baseSnapshot = CanonicalJsonTests.Snapshot();
        ChallengeItem item = new(new ItemKey(itemKey), "Other", ChallengeItemKind.Weapon, "Sword", [PrimaryStat.Strength]);
        DrawAudit sourceAudit = baseSnapshot.Audit;
        var audit = new DrawAudit(
            sourceAudit.AlgorithmId,
            sourceAudit.SeedHex,
            sourceAudit.CatalogVersion,
            sourceAudit.NormalizedFilters,
            sourceAudit.EligiblePoolHash,
            item.Key,
            sourceAudit.SelectedTicketIndex);
        return new RunSnapshot(new RunId(Guid.Parse(id)), item, audit, RunLifecycle.Active, RunBuildState.Pending, baseSnapshot.CreatedAtUtc, 0);
    }

    private static RunCommitResult CommitAfterGate(SqliteRunRepository repository, RunSnapshot snapshot, long revision, Barrier gate, CancellationToken cancellationToken)
    {
        WaitAtGate(gate, cancellationToken);
        return repository.Commit(snapshot, revision);
    }

    private static Exception? AbandonAfterGate(SqliteRunRepository repository, RunSnapshot snapshot, Barrier gate, CancellationToken cancellationToken)
    {
        WaitAtGate(gate, cancellationToken);
        try
        {
            repository.Abandon(snapshot.Id, snapshot.Version, new DateTimeOffset(2026, 8, 14, 16, 0, 0, TimeSpan.Zero));
            return null;
        }
        catch (Exception exception)
        {
            return exception;
        }
    }

    private static Exception? StageAfterGate(SqliteRunRepository repository, RunSnapshot snapshot, Barrier gate, CancellationToken cancellationToken)
    {
        WaitAtGate(gate, cancellationToken);
        try
        {
            repository.UpdateBuildState(snapshot.Id, snapshot.Version, RunBuildState.Staging);
            return null;
        }
        catch (Exception exception)
        {
            return exception;
        }
    }

    private static void AssertStateUnchanged(string databasePath, SqliteRunRepository repository, RunSnapshot expected, long revision, long eventCount, long ledgerCount, long markerCount)
    {
        AssertRunValueEqual(expected, repository.Get(expected.Id));
        Assert.Equal(revision, repository.GetDrawState().Revision);
        Assert.Equal(eventCount, ScalarInt64(databasePath, "SELECT COUNT(*) FROM run_events;"));
        Assert.Equal(ledgerCount, ScalarInt64(databasePath, "SELECT COUNT(*) FROM challenge_ledger;"));
        Assert.Equal(markerCount, ScalarInt64(databasePath, "SELECT COUNT(*) FROM abandoned_items;"));
    }

    private static async Task<T[]> AwaitConcurrentAttempts<T>(TemporaryDatabase databaseFile, CancellationTokenSource cancellation, params Task<T>[] attempts)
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
                databaseFile.DisposeAfter(allAttempts);
                throw new TimeoutException("Concurrent repository workers did not settle after cancellation.", cleanupException);
            }

            throw new TimeoutException("Concurrent repository workers did not complete in time.", exception);
        }
    }

    private static void WaitAtGate(Barrier gate, CancellationToken cancellationToken)
    {
        if (!gate.SignalAndWait(SynchronizationTimeout, cancellationToken))
        {
            throw new TimeoutException("The concurrent repository test participants did not reach the synchronization gate in time.");
        }
    }

    private static void AssertRunValueEqual(RunSnapshot expected, RunSnapshot actual)
    {
        Assert.Equal(expected.Id, actual.Id);
        Assert.Equal(expected.Item.Key, actual.Item.Key);
        Assert.Equal(expected.Item.DisplayName, actual.Item.DisplayName);
        Assert.Equal(expected.Item.Kind, actual.Item.Kind);
        Assert.Equal(expected.Item.ClassName, actual.Item.ClassName);
        Assert.Equal(expected.Item.Affinities.OrderBy(value => value), actual.Item.Affinities.OrderBy(value => value));
        Assert.Equal(CanonicalJson.SerializeDrawAudit(expected.Audit), CanonicalJson.SerializeDrawAudit(actual.Audit));
        Assert.Equal(expected.Lifecycle, actual.Lifecycle);
        Assert.Equal(expected.BuildState, actual.BuildState);
        Assert.Equal(expected.CreatedAtUtc, actual.CreatedAtUtc);
        Assert.Equal(expected.Version, actual.Version);
    }

    private static long ScalarInt64(string databasePath, string commandText) => Convert.ToInt64(Scalar(databasePath, commandText));

    private static string ScalarString(string databasePath, string commandText) => Convert.ToString(Scalar(databasePath, commandText))!;

    private static object? Scalar(string databasePath, string commandText)
    {
        using SqliteConnection connection = new RawrDatabase(databasePath).OpenConnection();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = commandText;
        return command.ExecuteScalar();
    }

    private static void ExecuteNonQuery(string databasePath, string commandText, params (string Name, object Value)[] parameters)
    {
        using SqliteConnection connection = new RawrDatabase(databasePath).OpenConnection();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = commandText;
        foreach ((string name, object value) in parameters)
        {
            command.Parameters.AddWithValue(name, value);
        }

        command.ExecuteNonQuery();
    }

    private sealed class RepositoryScope : IDisposable
    {
        public RepositoryScope(string path) => Value = new SqliteRunRepository(new RawrDatabase(path));

        public SqliteRunRepository Value { get; }

        public void Dispose()
        {
        }
    }

    private sealed class TemporaryDatabase : IDisposable
    {
        private int _deferredDisposal;

        private TemporaryDatabase(string path) => Path = path;

        public string Path { get; }

        public static TemporaryDatabase Create()
        {
            string directory = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"rawr-sqlite-tests-{Guid.NewGuid():N}");
            Directory.CreateDirectory(directory);
            return new TemporaryDatabase(System.IO.Path.Combine(directory, "rawr.db"));
        }

        public void Dispose()
        {
            if (Volatile.Read(ref _deferredDisposal) != 0)
            {
                return;
            }

            DeleteDirectory();
        }

        public void DisposeAfter(Task task)
        {
            if (Interlocked.Exchange(ref _deferredDisposal, 1) == 0)
            {
                _ = task.ContinueWith(
                    _ => DeleteDirectory(),
                    CancellationToken.None,
                    TaskContinuationOptions.None,
                    TaskScheduler.Default);
            }
        }

        private void DeleteDirectory()
        {
            string? directory = System.IO.Path.GetDirectoryName(Path);
            if (directory is not null && Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }
}

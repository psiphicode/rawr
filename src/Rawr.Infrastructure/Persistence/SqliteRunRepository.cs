using System.Globalization;
using Microsoft.Data.Sqlite;
using Rawr.Core.ChallengeItems;
using Rawr.Core.Runs;

namespace Rawr.Infrastructure.Persistence;

public sealed class SqliteRunRepository : IRunRepository
{
    private readonly RawrDatabase _database;

    public SqliteRunRepository(RawrDatabase database)
    {
        ArgumentNullException.ThrowIfNull(database);
        _database = database;
        new DatabaseMigrator(database).Migrate();
    }

    public RunSnapshot? GetActive() => ExecuteWithStorageFailure(GetActiveCore);

    private RunSnapshot? GetActiveCore()
    {
        using SqliteConnection connection = _database.OpenConnection();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "SELECT run_id, snapshot_json, audit_json, lifecycle, build_state, challenge_key, created_at_utc, version FROM runs WHERE lifecycle = 'committed';";
        using SqliteDataReader reader = command.ExecuteReader();
        if (!reader.Read())
        {
            return null;
        }

        RunSnapshot active = ReadRun(reader);
        if (reader.Read())
        {
            throw new InvalidOperationException("The database contains more than one committed run.");
        }

        return active;
    }

    public RunDrawState GetDrawState() => ExecuteWithStorageFailure(GetDrawStateCore);

    private RunDrawState GetDrawStateCore()
    {
        using SqliteConnection connection = _database.OpenConnection();
        DatabaseMigrator.ExecuteNonQuery(connection, "BEGIN;");
        try
        {
            long revision = Convert.ToInt64(DatabaseMigrator.ExecuteScalar(connection, "SELECT revision FROM draw_state WHERE id = 1;"), CultureInfo.InvariantCulture);
            IReadOnlyList<ChallengeLedgerEntry> ledger = ReadLedger(connection);
            var prior = ReadKeys(connection, "SELECT challenge_key FROM prior_completions;").ToHashSet();
            var state = new RunDrawState(
                revision,
                ReadKeys(connection, "SELECT challenge_key FROM runs WHERE lifecycle = 'committed' ORDER BY challenge_key COLLATE BINARY;"),
                ledger.Where(entry => entry.Lifecycle == RunLifecycle.Completed).Select(entry => entry.ItemKey).Concat(prior),
                ReadKeys(connection, "SELECT challenge_key FROM abandoned_items;").Except(prior));
            DatabaseMigrator.ExecuteNonQuery(connection, "COMMIT;");
            return state;
        }
        catch
        {
            DatabaseMigrator.Rollback(connection);
            throw;
        }
    }

    public RunSnapshot Get(RunId runId) => ExecuteWithStorageFailure(() => GetCore(runId));

    public IReadOnlyList<ItemKey> GetPriorCompletions() => ExecuteWithStorageFailure(() =>
    {
        using SqliteConnection connection = _database.OpenConnection();
        return ReadKeys(connection, "SELECT challenge_key FROM prior_completions ORDER BY challenge_key COLLATE BINARY;");
    });

    public void UpdatePriorCompletions(IReadOnlyCollection<ItemKey> itemKeys, bool completed, long expectedDrawStateRevision) =>
        ExecuteWithStorageFailure(() =>
        {
            using SqliteConnection connection = _database.OpenConnection();
            DatabaseMigrator.BeginImmediate(connection);
            try
            {
                long revision = Convert.ToInt64(DatabaseMigrator.ExecuteScalar(connection,
                    "SELECT revision FROM draw_state WHERE id = 1;"), CultureInfo.InvariantCulture);
                if (revision != expectedDrawStateRevision)
                    throw new RunConflictException("The displayed draw state is stale.");

                using SqliteCommand command = connection.CreateCommand();
                command.CommandText = completed ? """
                    INSERT OR IGNORE INTO prior_completions (challenge_key)
                    SELECT $key WHERE NOT EXISTS (
                        SELECT 1 FROM runs WHERE challenge_key = $key AND lifecycle IN ('committed', 'completed')
                    );
                    """ : "DELETE FROM prior_completions WHERE challenge_key = $key;";
                var keyParameter = command.Parameters.Add("$key", SqliteType.Text);
                int changed = 0;
                foreach (ItemKey key in itemKeys)
                {
                    keyParameter.Value = key.Value;
                    changed += command.ExecuteNonQuery();
                }
                if (changed > 0)
                    DatabaseMigrator.ExecuteNonQuery(connection, "UPDATE draw_state SET revision = revision + 1 WHERE id = 1;");
                DatabaseMigrator.ExecuteNonQuery(connection, "COMMIT;");
            }
            catch
            {
                DatabaseMigrator.Rollback(connection);
                throw;
            }
        });

    private RunSnapshot GetCore(RunId runId)
    {
        ArgumentNullException.ThrowIfNull(runId);
        using SqliteConnection connection = _database.OpenConnection();
        return ReadRequiredRun(connection, runId);
    }

    public RunCommitResult Commit(RunSnapshot run, long expectedDrawStateRevision) =>
        ExecuteWithStorageFailure(() => CommitCore(run, expectedDrawStateRevision));

    private RunCommitResult CommitCore(RunSnapshot run, long expectedDrawStateRevision)
    {
        ArgumentNullException.ThrowIfNull(run);
        if (expectedDrawStateRevision < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(expectedDrawStateRevision));
        }

        using SqliteConnection connection = _database.OpenConnection();
        try
        {
            DatabaseMigrator.BeginImmediate(connection);
            if (Convert.ToInt64(DatabaseMigrator.ExecuteScalar(connection, "SELECT revision FROM draw_state WHERE id = 1;"), CultureInfo.InvariantCulture) != expectedDrawStateRevision)
            {
                DatabaseMigrator.ExecuteNonQuery(connection, "ROLLBACK;");
                return new StaleRunDrawState();
            }

            if (run.Lifecycle != RunLifecycle.Active || run.BuildState != RunBuildState.Pending || run.Version != 0)
            {
                throw new RunConflictException("The run cannot be committed with its current version token.");
            }

            RunSnapshot committed = run.WithVersion(1);
            if (ExecuteConditionalRevisionIncrement(connection, expectedDrawStateRevision) != 1)
            {
                DatabaseMigrator.ExecuteNonQuery(connection, "ROLLBACK;");
                return new StaleRunDrawState();
            }

            InsertRun(connection, committed);
            InsertEvent(connection, committed, "committed", committed.CreatedAtUtc);
            DatabaseMigrator.ExecuteNonQuery(connection, "COMMIT;");
            return new RunCommitted(committed);
        }
        catch (SqliteException exception) when (IsActiveRunConstraint(exception))
        {
            DatabaseMigrator.Rollback(connection);
            throw new RunConflictException("The run conflicts with persisted state.");
        }
        catch (SqliteException exception) when (SqliteStorageFailure.IsExpected(exception))
        {
            DatabaseMigrator.Rollback(connection);
            throw SqliteStorageFailure.Create(exception);
        }
        catch
        {
            DatabaseMigrator.Rollback(connection);
            throw;
        }
    }

    public RunSnapshot UpdateBuildState(RunId runId, long expectedVersion, RunBuildState buildState) =>
        ExecuteWithStorageFailure(() => UpdateBuildStateCore(runId, expectedVersion, buildState));

    public RunSnapshot UpdateVictoryCondition(RunId runId, long expectedVersion, VictoryCondition condition) =>
        ExecuteWithStorageFailure(() =>
        {
            ArgumentNullException.ThrowIfNull(runId);
            using SqliteConnection connection = _database.OpenConnection();
            RunSnapshot existing = ReadRequiredRun(connection, runId);
            if (existing.Version != expectedVersion) throw new RunConflictException("The run version token is stale.");
            RunSnapshot updated = existing.WithVictoryCondition(condition).WithVersion(existing.Version + 1);
            using SqliteCommand command = connection.CreateCommand();
            command.CommandText = "UPDATE runs SET version = $version, snapshot_json = $snapshot WHERE run_id = $runId AND lifecycle = 'committed' AND version = $expectedVersion;";
            command.Parameters.AddWithValue("$version", updated.Version);
            command.Parameters.AddWithValue("$snapshot", CanonicalJson.SerializeRunSnapshot(updated));
            command.Parameters.AddWithValue("$runId", runId.Value.ToString("D"));
            command.Parameters.AddWithValue("$expectedVersion", expectedVersion);
            if (command.ExecuteNonQuery() != 1) throw new RunConflictException("The run version token is stale.");
            return updated;
        });

    private RunSnapshot UpdateBuildStateCore(RunId runId, long expectedVersion, RunBuildState buildState)
    {
        ArgumentNullException.ThrowIfNull(runId);
        if (expectedVersion < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(expectedVersion));
        }

        using SqliteConnection connection = _database.OpenConnection();
        RunSnapshot existing = ReadRequiredRun(connection, runId);
        if (existing.Version != expectedVersion)
        {
            throw new RunConflictException("The run version token is stale.");
        }

        if (existing.Lifecycle != RunLifecycle.Active)
        {
            throw new InvalidOperationException("Only active runs can be changed.");
        }

        RunSnapshot updated = existing.TransitionBuildState(buildState).WithVersion(existing.Version + 1);
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "UPDATE runs SET build_state = $buildState, version = $version, snapshot_json = $snapshot WHERE run_id = $runId AND lifecycle = 'committed' AND version = $expectedVersion;";
        command.Parameters.AddWithValue("$buildState", StoredBuildState(updated.BuildState));
        command.Parameters.AddWithValue("$version", updated.Version);
        command.Parameters.AddWithValue("$snapshot", CanonicalJson.SerializeRunSnapshot(updated));
        command.Parameters.AddWithValue("$runId", updated.Id.Value.ToString("D"));
        command.Parameters.AddWithValue("$expectedVersion", expectedVersion);
        if (command.ExecuteNonQuery() != 1)
        {
            throw new RunConflictException("The run version token is stale.");
        }

        return updated;
    }

    public RunSnapshot Complete(RunId runId, long expectedVersion, DateTimeOffset completedAtUtc) =>
        ExecuteWithStorageFailure(() =>
            ChangeLifecycle(runId, expectedVersion, completedAtUtc, RunLifecycle.Completed));

    public RunSnapshot Abandon(RunId runId, long expectedVersion, DateTimeOffset abandonedAtUtc) =>
        ExecuteWithStorageFailure(() =>
            ChangeLifecycle(runId, expectedVersion, abandonedAtUtc, RunLifecycle.Abandoned));

    public void RestoreAbandonedItem(ItemKey itemKey, long expectedDrawStateRevision) =>
        ExecuteWithStorageFailure(() => RestoreAbandonedItemCore(itemKey, expectedDrawStateRevision));

    private void RestoreAbandonedItemCore(ItemKey itemKey, long expectedDrawStateRevision)
    {
        ArgumentNullException.ThrowIfNull(itemKey);
        if (expectedDrawStateRevision < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(expectedDrawStateRevision));
        }

        using SqliteConnection connection = _database.OpenConnection();
        DatabaseMigrator.BeginImmediate(connection);
        try
        {
            long currentRevision = Convert.ToInt64(
                DatabaseMigrator.ExecuteScalar(connection, "SELECT revision FROM draw_state WHERE id = 1;"),
                CultureInfo.InvariantCulture);
            if (currentRevision != expectedDrawStateRevision)
            {
                throw new RunConflictException("The displayed draw state is stale.");
            }

            using SqliteCommand delete = connection.CreateCommand();
            delete.CommandText = "DELETE FROM abandoned_items WHERE challenge_key = $challengeKey;";
            delete.Parameters.AddWithValue("$challengeKey", itemKey.Value);
            if (delete.ExecuteNonQuery() == 1)
            {
                DatabaseMigrator.ExecuteNonQuery(connection, "UPDATE draw_state SET revision = revision + 1 WHERE id = 1;");
            }

            DatabaseMigrator.ExecuteNonQuery(connection, "COMMIT;");
        }
        catch
        {
            DatabaseMigrator.Rollback(connection);
            throw;
        }
    }

    public IReadOnlyList<ChallengeLedgerEntry> GetLedger() => ExecuteWithStorageFailure(GetLedgerCore);

    private IReadOnlyList<ChallengeLedgerEntry> GetLedgerCore()
    {
        using SqliteConnection connection = _database.OpenConnection();
        return ReadLedger(connection);
    }

    private static IReadOnlyList<ChallengeLedgerEntry> ReadLedger(SqliteConnection connection)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = """
            SELECT run.run_id, run.snapshot_json, run.audit_json, run.lifecycle, run.build_state,
                   run.challenge_key, run.created_at_utc, run.version,
                   event.run_id, event.lifecycle, event.occurred_at_utc, event.snapshot_json,
                   ledger.run_id, ledger.challenge_key, ledger.lifecycle, ledger.occurred_at_utc
            FROM runs AS run
            LEFT JOIN run_events AS event
                ON event.run_id = run.run_id AND event.lifecycle IN ('completed', 'abandoned')
            LEFT JOIN challenge_ledger AS ledger ON ledger.run_id = run.run_id
            WHERE run.lifecycle IN ('completed', 'abandoned')
            ORDER BY ledger.ledger_id;
            """;
        var entries = new List<ChallengeLedgerEntry>();
        var terminalRunIds = new HashSet<RunId>();
        using (SqliteDataReader reader = command.ExecuteReader())
        {
            while (reader.Read())
            {
                RunSnapshot persistedRun = ReadRun(reader);
                if (!terminalRunIds.Add(persistedRun.Id))
                {
                    throw new InvalidOperationException("A terminal run does not have exactly one terminal event and ledger entry.");
                }

                if (reader.IsDBNull(8) || reader.IsDBNull(9) || reader.IsDBNull(10) || reader.IsDBNull(11))
                {
                    throw new InvalidOperationException("A terminal run has no immutable terminal event.");
                }

                if (reader.IsDBNull(12) || reader.IsDBNull(13) || reader.IsDBNull(14) || reader.IsDBNull(15))
                {
                    throw new InvalidOperationException("A terminal run has no challenge ledger entry.");
                }

                RunId eventRunId = new(Guid.ParseExact(reader.GetString(8), "D"));
                RunLifecycle eventLifecycle = ParseLedgerLifecycle(reader.GetString(9));
                DateTimeOffset eventOccurredAtUtc = ParseTimestamp(reader.GetString(10));
                RunSnapshot terminalEvent = CanonicalJson.DeserializeRunSnapshot(reader.GetString(11));
                RunId ledgerRunId = new(Guid.ParseExact(reader.GetString(12), "D"));
                ItemKey ledgerItemKey = new(reader.GetString(13));
                RunLifecycle ledgerLifecycle = ParseLedgerLifecycle(reader.GetString(14));
                DateTimeOffset ledgerOccurredAtUtc = ParseTimestamp(reader.GetString(15));
                if (eventRunId != persistedRun.Id
                    || eventLifecycle != persistedRun.Lifecycle
                    || !string.Equals(
                        CanonicalJson.SerializeRunSnapshot(terminalEvent),
                        CanonicalJson.SerializeRunSnapshot(persistedRun),
                        StringComparison.Ordinal)
                    || ledgerRunId != persistedRun.Id
                    || ledgerItemKey != persistedRun.Item.Key
                    || ledgerLifecycle != persistedRun.Lifecycle
                    || ledgerOccurredAtUtc != eventOccurredAtUtc)
                {
                    throw new InvalidOperationException("The terminal run, immutable event, and challenge ledger entry are inconsistent.");
                }

                entries.Add(new ChallengeLedgerEntry(
                    ledgerRunId,
                    ledgerItemKey,
                    ledgerLifecycle,
                    ledgerOccurredAtUtc));
            }
        }

        using SqliteCommand orphanCommand = connection.CreateCommand();
        orphanCommand.CommandText = """
            SELECT
                (SELECT COUNT(*)
                 FROM run_events AS event
                 LEFT JOIN runs AS run ON run.run_id = event.run_id
                 WHERE event.lifecycle IN ('completed', 'abandoned')
                   AND (run.run_id IS NULL OR run.lifecycle NOT IN ('completed', 'abandoned')))
              + (SELECT COUNT(*)
                 FROM challenge_ledger AS ledger
                 LEFT JOIN runs AS run ON run.run_id = ledger.run_id
                 WHERE run.run_id IS NULL OR run.lifecycle NOT IN ('completed', 'abandoned'));
            """;
        if (Convert.ToInt64(orphanCommand.ExecuteScalar(), CultureInfo.InvariantCulture) != 0)
        {
            throw new InvalidOperationException("A terminal event or challenge ledger entry has no matching terminal run.");
        }

        return entries;
    }

    public IReadOnlyList<ItemKey> GetAbandonedItemKeys() => ExecuteWithStorageFailure(GetAbandonedItemKeysCore);

    private IReadOnlyList<ItemKey> GetAbandonedItemKeysCore()
    {
        using SqliteConnection connection = _database.OpenConnection();
        return ReadKeys(connection, "SELECT challenge_key FROM abandoned_items ORDER BY challenge_key COLLATE BINARY;");
    }

    private RunSnapshot ChangeLifecycle(RunId runId, long expectedVersion, DateTimeOffset occurredAtUtc, RunLifecycle lifecycle)
    {
        ArgumentNullException.ThrowIfNull(runId);
        if (expectedVersion < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(expectedVersion));
        }

        if (occurredAtUtc.Offset != TimeSpan.Zero)
        {
            throw new ArgumentException("A ledger timestamp must be UTC.", nameof(occurredAtUtc));
        }

        using SqliteConnection connection = _database.OpenConnection();
        DatabaseMigrator.BeginImmediate(connection);
        try
        {
            RunSnapshot existing = ReadRequiredRun(connection, runId);
            if (existing.Version != expectedVersion)
            {
                throw new RunConflictException("The run version token is stale.");
            }

            if (existing.Lifecycle != RunLifecycle.Active)
            {
                throw new InvalidOperationException("Only active runs can be completed or abandoned.");
            }

            RunSnapshot terminal = lifecycle == RunLifecycle.Completed
                ? existing.Complete().WithVersion(existing.Version + 1)
                : existing.Abandon().WithVersion(existing.Version + 1);
            UpdateTerminalRun(connection, terminal, expectedVersion);
            InsertEvent(connection, terminal, StoredLifecycle(terminal.Lifecycle), occurredAtUtc);
            InsertLedger(connection, terminal, occurredAtUtc);
            if (terminal.Lifecycle == RunLifecycle.Abandoned)
            {
                using SqliteCommand marker = connection.CreateCommand();
                marker.CommandText = "INSERT OR IGNORE INTO abandoned_items (challenge_key) VALUES ($challengeKey);";
                marker.Parameters.AddWithValue("$challengeKey", terminal.Item.Key.Value);
                marker.ExecuteNonQuery();
            }

            DatabaseMigrator.ExecuteNonQuery(connection, "UPDATE draw_state SET revision = revision + 1 WHERE id = 1;");
            DatabaseMigrator.ExecuteNonQuery(connection, "COMMIT;");
            return terminal;
        }
        catch
        {
            DatabaseMigrator.Rollback(connection);
            throw;
        }
    }

    private static void InsertRun(SqliteConnection connection, RunSnapshot run)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "INSERT INTO runs (run_id, lifecycle, build_state, challenge_key, created_at_utc, version, snapshot_json, audit_json) VALUES ($runId, $lifecycle, $buildState, $challengeKey, $createdAtUtc, $version, $snapshot, $audit);";
        command.Parameters.AddWithValue("$runId", run.Id.Value.ToString("D"));
        command.Parameters.AddWithValue("$lifecycle", StoredLifecycle(run.Lifecycle));
        command.Parameters.AddWithValue("$buildState", StoredBuildState(run.BuildState));
        command.Parameters.AddWithValue("$challengeKey", run.Item.Key.Value);
        command.Parameters.AddWithValue("$createdAtUtc", Timestamp(run.CreatedAtUtc));
        command.Parameters.AddWithValue("$version", run.Version);
        command.Parameters.AddWithValue("$snapshot", CanonicalJson.SerializeRunSnapshot(run));
        command.Parameters.AddWithValue("$audit", CanonicalJson.SerializeDrawAudit(run.Audit));
        command.ExecuteNonQuery();
    }

    private static void UpdateTerminalRun(SqliteConnection connection, RunSnapshot run, long expectedVersion)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "UPDATE runs SET lifecycle = $lifecycle, version = $version, snapshot_json = $snapshot WHERE run_id = $runId AND lifecycle = 'committed' AND version = $expectedVersion;";
        command.Parameters.AddWithValue("$lifecycle", StoredLifecycle(run.Lifecycle));
        command.Parameters.AddWithValue("$version", run.Version);
        command.Parameters.AddWithValue("$snapshot", CanonicalJson.SerializeRunSnapshot(run));
        command.Parameters.AddWithValue("$runId", run.Id.Value.ToString("D"));
        command.Parameters.AddWithValue("$expectedVersion", expectedVersion);
        if (command.ExecuteNonQuery() != 1)
        {
            throw new RunConflictException("The run version token is stale.");
        }
    }

    private static void InsertEvent(SqliteConnection connection, RunSnapshot run, string lifecycle, DateTimeOffset occurredAtUtc)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "INSERT INTO run_events (run_id, lifecycle, occurred_at_utc, snapshot_json) VALUES ($runId, $lifecycle, $occurredAtUtc, $snapshot);";
        command.Parameters.AddWithValue("$runId", run.Id.Value.ToString("D"));
        command.Parameters.AddWithValue("$lifecycle", lifecycle);
        command.Parameters.AddWithValue("$occurredAtUtc", Timestamp(occurredAtUtc));
        command.Parameters.AddWithValue("$snapshot", CanonicalJson.SerializeRunSnapshot(run));
        command.ExecuteNonQuery();
    }

    private static void InsertLedger(SqliteConnection connection, RunSnapshot run, DateTimeOffset occurredAtUtc)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "INSERT INTO challenge_ledger (run_id, challenge_key, lifecycle, occurred_at_utc) VALUES ($runId, $challengeKey, $lifecycle, $occurredAtUtc);";
        command.Parameters.AddWithValue("$runId", run.Id.Value.ToString("D"));
        command.Parameters.AddWithValue("$challengeKey", run.Item.Key.Value);
        command.Parameters.AddWithValue("$lifecycle", StoredLifecycle(run.Lifecycle));
        command.Parameters.AddWithValue("$occurredAtUtc", Timestamp(occurredAtUtc));
        command.ExecuteNonQuery();
    }

    private static int ExecuteConditionalRevisionIncrement(SqliteConnection connection, long expectedRevision)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "UPDATE draw_state SET revision = revision + 1 WHERE id = 1 AND revision = $revision;";
        command.Parameters.AddWithValue("$revision", expectedRevision);
        return command.ExecuteNonQuery();
    }

    private static RunSnapshot ReadRequiredRun(SqliteConnection connection, RunId runId)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "SELECT run_id, snapshot_json, audit_json, lifecycle, build_state, challenge_key, created_at_utc, version FROM runs WHERE run_id = $runId;";
        command.Parameters.AddWithValue("$runId", runId.Value.ToString("D"));
        using SqliteDataReader reader = command.ExecuteReader();
        if (!reader.Read())
        {
            throw new KeyNotFoundException($"The run '{runId}' was not found.");
        }

        return ReadRun(reader);
    }

    private static RunSnapshot ReadRun(SqliteDataReader reader)
    {
        RunSnapshot snapshot = CanonicalJson.DeserializeRunSnapshot(reader.GetString(1));
        var audit = CanonicalJson.DeserializeDrawAudit(reader.GetString(2));
        if (!string.Equals(CanonicalJson.SerializeDrawAudit(snapshot.Audit), CanonicalJson.SerializeDrawAudit(audit), StringComparison.Ordinal)
            || !string.Equals(snapshot.Id.Value.ToString("D"), reader.GetString(0), StringComparison.Ordinal)
            || !string.Equals(StoredLifecycle(snapshot.Lifecycle), reader.GetString(3), StringComparison.Ordinal)
            || !string.Equals(StoredBuildState(snapshot.BuildState), reader.GetString(4), StringComparison.Ordinal)
            || !string.Equals(snapshot.Item.Key.Value, reader.GetString(5), StringComparison.Ordinal)
            || !string.Equals(Timestamp(snapshot.CreatedAtUtc), reader.GetString(6), StringComparison.Ordinal)
            || snapshot.Version != reader.GetInt64(7))
        {
            throw new InvalidOperationException("The persisted run indexes do not match its immutable snapshot.");
        }

        return snapshot;
    }

    private static IReadOnlyList<ItemKey> ReadKeys(SqliteConnection connection, string commandText)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = commandText;
        using SqliteDataReader reader = command.ExecuteReader();
        var keys = new List<ItemKey>();
        while (reader.Read())
        {
            keys.Add(new ItemKey(reader.GetString(0)));
        }

        return keys;
    }

    private static string StoredLifecycle(RunLifecycle lifecycle) => lifecycle switch
    {
        RunLifecycle.Active => "committed",
        RunLifecycle.Completed => "completed",
        RunLifecycle.Abandoned => "abandoned",
        _ => throw new ArgumentOutOfRangeException(nameof(lifecycle)),
    };

    private static RunLifecycle ParseLedgerLifecycle(string lifecycle) => lifecycle switch
    {
        "completed" => RunLifecycle.Completed,
        "abandoned" => RunLifecycle.Abandoned,
        _ => throw new InvalidOperationException("The persisted ledger lifecycle is not supported."),
    };

    private static string StoredBuildState(RunBuildState buildState) => buildState.ToString().ToLowerInvariant();

    private static string Timestamp(DateTimeOffset value) => value.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture);

    private static DateTimeOffset ParseTimestamp(string value)
    {
        DateTimeOffset timestamp = DateTimeOffset.ParseExact(value, "O", CultureInfo.InvariantCulture, DateTimeStyles.None);
        if (timestamp.Offset != TimeSpan.Zero)
        {
            throw new InvalidOperationException("The persisted ledger timestamp is not UTC.");
        }

        return timestamp;
    }

    private static bool IsActiveRunConstraint(SqliteException exception) => exception.SqliteErrorCode == 19
        && (exception.Message.Contains("ux_runs_single_committed", StringComparison.Ordinal)
            || exception.Message.Contains("runs.lifecycle", StringComparison.Ordinal));

    private static T ExecuteWithStorageFailure<T>(Func<T> operation)
    {
        try
        {
            return operation();
        }
        catch (SqliteException exception) when (SqliteStorageFailure.IsExpected(exception))
        {
            throw SqliteStorageFailure.Create(exception);
        }
    }

    private static void ExecuteWithStorageFailure(Action operation)
    {
        try
        {
            operation();
        }
        catch (SqliteException exception) when (SqliteStorageFailure.IsExpected(exception))
        {
            throw SqliteStorageFailure.Create(exception);
        }
    }
}

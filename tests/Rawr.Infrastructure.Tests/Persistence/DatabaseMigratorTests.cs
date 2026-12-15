using Microsoft.Data.Sqlite;
using Rawr.Core.Runs;
using Rawr.Infrastructure.Persistence;
using Xunit;

namespace Rawr.Infrastructure.Tests.Persistence;

public sealed class DatabaseMigratorTests
{
    [Fact]
    public void New_database_migrates_to_current_schema_with_foreign_keys_enabled()
    {
        using var databaseFile = TemporaryDatabase.Create();
        var database = new RawrDatabase(databaseFile.Path);

        new DatabaseMigrator(database).Migrate();

        using SqliteConnection connection = database.OpenConnection();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "SELECT version FROM schema_info WHERE id = 1;";
        Assert.Equal(DatabaseMigrator.CurrentSchemaVersion, Convert.ToInt32(command.ExecuteScalar()));

        command.CommandText = "PRAGMA foreign_keys;";
        Assert.Equal(1L, Convert.ToInt64(command.ExecuteScalar()));
    }

    [Fact]
    public void Migration_is_idempotent()
    {
        using var databaseFile = TemporaryDatabase.Create();
        var migrator = new DatabaseMigrator(new RawrDatabase(databaseFile.Path));

        migrator.Migrate();
        migrator.Migrate();
    }

    [Fact]
    public void Migration_rejects_a_newer_schema_version()
    {
        using var databaseFile = TemporaryDatabase.Create();
        var database = new RawrDatabase(databaseFile.Path);
        var migrator = new DatabaseMigrator(database);
        migrator.Migrate();
        using (SqliteConnection connection = database.OpenConnection())
        using (SqliteCommand command = connection.CreateCommand())
        {
            command.CommandText = "UPDATE schema_info SET version = $version WHERE id = 1;";
            command.Parameters.AddWithValue("$version", DatabaseMigrator.CurrentSchemaVersion + 1);
            command.ExecuteNonQuery();
        }

        Assert.Throws<InvalidOperationException>(migrator.Migrate);
    }

    [Fact]
    public void Opened_connections_use_an_explicit_busy_timeout_for_competing_writers()
    {
        using var databaseFile = TemporaryDatabase.Create();
        using SqliteConnection connection = new RawrDatabase(databaseFile.Path).OpenConnection();

        Assert.Equal(5, connection.DefaultTimeout);
    }

    [Fact]
    public void Unavailable_database_path_is_translated_to_a_typed_storage_failure()
    {
        string missingDirectory = Path.Combine(Path.GetTempPath(), $"rawr-missing-{Guid.NewGuid():N}");
        var database = new RawrDatabase(Path.Combine(missingDirectory, "runs.sqlite"));

        RunStorageException failure = Assert.Throws<RunStorageException>(() => database.OpenConnection());

        SqliteException inner = Assert.IsType<SqliteException>(failure.InnerException);
        Assert.Equal(14, inner.SqliteErrorCode);
    }

    [Theory]
    [InlineData(3)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(8)]
    [InlineData(10)]
    [InlineData(13)]
    [InlineData(14)]
    public void Expected_operational_sqlite_conditions_preserve_the_concrete_inner_failure(int sqliteErrorCode)
    {
        var sqliteFailure = new SqliteException("Injected operational failure.", sqliteErrorCode);

        Assert.True(SqliteStorageFailure.IsExpected(sqliteFailure));
        RunStorageException translated = SqliteStorageFailure.Create(sqliteFailure);
        Assert.Same(sqliteFailure, translated.InnerException);
    }

    [Theory]
    [InlineData(11)]
    [InlineData(19)]
    [InlineData(26)]
    public void Corruption_constraints_and_invalid_database_content_are_not_operational_failures(int sqliteErrorCode)
    {
        var sqliteFailure = new SqliteException("Injected non-operational failure.", sqliteErrorCode);

        Assert.False(SqliteStorageFailure.IsExpected(sqliteFailure));
    }

    [Fact]
    public void Migration_rejects_a_second_terminal_event_for_a_run()
    {
        using var databaseFile = TemporaryDatabase.Create();
        var database = new RawrDatabase(databaseFile.Path);
        var repository = new SqliteRunRepository(database);
        RunSnapshot committed = Assert.IsType<RunCommitted>(repository.Commit(CanonicalJsonTests.Snapshot().WithVersion(0), 0)).Run;
        RunSnapshot completed = repository.Complete(committed.Id, committed.Version, new DateTimeOffset(2026, 8, 14, 16, 0, 0, TimeSpan.Zero));

        using SqliteConnection connection = database.OpenConnection();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "INSERT INTO run_events (run_id, lifecycle, occurred_at_utc, snapshot_json) VALUES ($runId, 'completed', $occurredAtUtc, $snapshot);";
        command.Parameters.AddWithValue("$runId", completed.Id.Value.ToString("D"));
        command.Parameters.AddWithValue("$occurredAtUtc", "2026-08-14T16:00:00.0000000+00:00");
        command.Parameters.AddWithValue("$snapshot", CanonicalJson.SerializeRunSnapshot(completed));

        Assert.Throws<SqliteException>(() => { command.ExecuteNonQuery(); });
    }

    private sealed class TemporaryDatabase : IDisposable
    {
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
            string? directory = System.IO.Path.GetDirectoryName(Path);
            if (directory is not null && Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }
}

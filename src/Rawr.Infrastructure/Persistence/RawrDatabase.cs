using Microsoft.Data.Sqlite;

namespace Rawr.Infrastructure.Persistence;

public sealed class RawrDatabase
{
    private readonly string _connectionString;

    public RawrDatabase(string databasePath)
        : this(databasePath, busyTimeoutSeconds: 5)
    {
    }

    internal RawrDatabase(string databasePath, int busyTimeoutSeconds)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);
        if (busyTimeoutSeconds < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(busyTimeoutSeconds));
        }

        DatabasePath = Path.GetFullPath(databasePath);
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = DatabasePath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            ForeignKeys = true,
            Pooling = false,
            DefaultTimeout = busyTimeoutSeconds,
        }.ToString();
    }

    public string DatabasePath { get; }

    public SqliteConnection OpenConnection()
    {
        var connection = new SqliteConnection(_connectionString);
        try
        {
            connection.Open();
            using (SqliteCommand enableForeignKeys = connection.CreateCommand())
            {
                enableForeignKeys.CommandText = "PRAGMA foreign_keys = ON;";
                enableForeignKeys.ExecuteNonQuery();
            }

            using SqliteCommand verifyForeignKeys = connection.CreateCommand();
            verifyForeignKeys.CommandText = "PRAGMA foreign_keys;";
            if (Convert.ToInt64(verifyForeignKeys.ExecuteScalar(), System.Globalization.CultureInfo.InvariantCulture) != 1)
            {
                throw new InvalidOperationException("SQLite foreign key enforcement could not be enabled.");
            }

            return connection;
        }
        catch (SqliteException exception) when (SqliteStorageFailure.IsExpected(exception))
        {
            connection.Dispose();
            throw SqliteStorageFailure.Create(exception);
        }
        catch
        {
            connection.Dispose();
            throw;
        }
    }
}

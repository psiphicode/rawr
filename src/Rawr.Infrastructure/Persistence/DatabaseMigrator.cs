using System.Reflection;
using Microsoft.Data.Sqlite;

namespace Rawr.Infrastructure.Persistence;

public sealed class DatabaseMigrator
{
    public const int CurrentSchemaVersion = 3;

    private readonly RawrDatabase _database;

    public DatabaseMigrator(RawrDatabase database)
    {
        ArgumentNullException.ThrowIfNull(database);
        _database = database;
    }

    public void Migrate()
    {
        using SqliteConnection connection = _database.OpenConnection();
        try
        {
            BeginImmediate(connection);
            ExecuteNonQuery(connection, "CREATE TABLE IF NOT EXISTS schema_info (id INTEGER PRIMARY KEY CHECK (id = 1), version INTEGER NOT NULL); INSERT OR IGNORE INTO schema_info (id, version) VALUES (1, 1);");
            int version = Convert.ToInt32(ExecuteScalar(connection, "SELECT version FROM schema_info WHERE id = 1;"), System.Globalization.CultureInfo.InvariantCulture);
            if (version > CurrentSchemaVersion)
            {
                throw new InvalidOperationException($"The database schema version {version} is newer than this application supports.");
            }

            ExecuteNonQuery(connection, InitialMigrationSql());
            if (version < 2)
            {
                ExecuteNonQuery(connection, MigrationSql("002_Progression.sql"));
            }
            if (version < 3)
            {
                ExecuteNonQuery(connection, MigrationSql("003_PriorCompletions.sql"));
            }

            if (version < CurrentSchemaVersion)
            {
                using SqliteCommand update = connection.CreateCommand();
                update.CommandText = "UPDATE schema_info SET version = $version WHERE id = 1;";
                update.Parameters.AddWithValue("$version", CurrentSchemaVersion);
                update.ExecuteNonQuery();
            }

            ExecuteNonQuery(connection, "COMMIT;");
        }
        catch (SqliteException exception) when (SqliteStorageFailure.IsExpected(exception))
        {
            Rollback(connection);
            throw SqliteStorageFailure.Create(exception);
        }
        catch
        {
            Rollback(connection);
            throw;
        }
    }

    private static string InitialMigrationSql()
        => MigrationSql("001_Initial.sql");

    private static string MigrationSql(string fileName)
    {
        string resourceName = $"Rawr.Infrastructure.Persistence.Migrations.{fileName}";
        using Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"The migration resource '{resourceName}' was not found.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    internal static void BeginImmediate(SqliteConnection connection) => ExecuteNonQuery(connection, "BEGIN IMMEDIATE;");

    internal static void Rollback(SqliteConnection connection)
    {
        try
        {
            ExecuteNonQuery(connection, "ROLLBACK;");
        }
        catch (SqliteException)
        {
        }
    }

    internal static object? ExecuteScalar(SqliteConnection connection, string commandText)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = commandText;
        return command.ExecuteScalar();
    }

    internal static void ExecuteNonQuery(SqliteConnection connection, string commandText)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = commandText;
        command.ExecuteNonQuery();
    }
}

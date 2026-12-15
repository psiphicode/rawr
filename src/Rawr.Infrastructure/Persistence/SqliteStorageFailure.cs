using Microsoft.Data.Sqlite;
using Rawr.Core.Runs;

namespace Rawr.Infrastructure.Persistence;

internal static class SqliteStorageFailure
{
    internal static bool IsExpected(SqliteException exception)
    {
        ArgumentNullException.ThrowIfNull(exception);
        return exception.SqliteErrorCode is 3 or 5 or 6 or 8 or 10 or 13 or 14;
    }

    internal static RunStorageException Create(SqliteException exception)
    {
        ArgumentNullException.ThrowIfNull(exception);
        return new RunStorageException(
            "Local run storage is temporarily unavailable.",
            exception);
    }
}

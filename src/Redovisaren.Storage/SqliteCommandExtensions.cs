using Microsoft.Data.Sqlite;

namespace Redovisaren.Storage;

internal static class SqliteCommandExtensions
{
    /// <summary>
    /// Runs every statement in a command and reports the first error. ExecuteNonQuery would not report
    /// an error in a statement that comes after one that returns rows, such as PRAGMA locking_mode.
    /// </summary>
    public static void RunAll(this SqliteCommand command)
    {
        using var reader = command.ExecuteReader();
        while (reader.NextResult())
        {
            // Each call runs the next statement.
        }
    }
}

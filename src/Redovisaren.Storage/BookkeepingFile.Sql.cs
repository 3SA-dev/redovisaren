using Microsoft.Data.Sqlite;

namespace Redovisaren.Storage;

// Transactions, commands and the reading of rows.
public sealed partial class BookkeepingFile
{
    /// <summary>
    /// Reads a value that the file stores by its name. Used in the read function of
    /// <see cref="Query{T}"/>, which reports an unknown name as a damaged file.
    /// </summary>
    private static TEnum ParseEnum<TEnum>(string text)
        where TEnum : struct, Enum =>
        Enum.TryParse<TEnum>(text, ignoreCase: false, out var value) && Enum.IsDefined(value)
            ? value
            : throw new FormatException($"Unknown value '{text}' for {typeof(TEnum).Name}.");

    /// <summary>
    /// Makes a change in one transaction: either all of it is written, or none of it. The file gets a new
    /// revision in the same transaction.
    /// </summary>
    private void Write(Action<SqliteTransaction> change)
    {
        using var transaction = _connection.BeginTransaction();
        change(transaction);
        WriteInfo(transaction, RevisionKey, Guid.NewGuid().ToString("N"));
        transaction.Commit();
    }

    private void Execute(SqliteTransaction? transaction, string sql, params (string Name, object? Value)[] parameters)
    {
        using var command = Command(sql, transaction, parameters);
        command.RunAll();
    }

    /// <summary>Runs a statement that gives the id of the row it wrote, such as an INSERT with RETURNING id.</summary>
    private long ExecuteForId(SqliteTransaction transaction, string sql, params (string Name, object? Value)[] parameters)
    {
        using var command = Command(sql, transaction, parameters);
        return (long)command.ExecuteScalar()!;
    }

    /// <summary>Runs a query and turns each row into a value.</summary>
    private List<T> Query<T>(string sql, Func<SqliteDataReader, T> read, params (string Name, object? Value)[] parameters)
    {
        using var command = Command(sql, transaction: null, parameters);
        using var reader = command.ExecuteReader();
        var rows = new List<T>();
        while (reader.Read())
        {
            rows.Add(ReadRow(reader, read));
        }

        return rows;
    }

    /// <summary>Turns a row into a value, whenever the file is read.</summary>
    private T ReadRow<T>(SqliteDataReader row, Func<SqliteDataReader, T> read)
    {
        try
        {
            return read(row);
        }
        catch (Exception e) when (IsUnreadable(e))
        {
            throw new BookkeepingFileException(BookkeepingFileErrorKind.NotABookkeepingFile, $"{Path} holds a value that cannot be read.", e);
        }
    }

    /// <summary>
    /// Whether SQLite or the core library's types refused a value from the file. A bookkeeping file
    /// never has such values, so the file is damaged or was changed by another program.
    /// </summary>
    private static bool IsUnreadable(Exception e) =>
        e is FormatException or InvalidCastException or OverflowException or ArgumentException or InvalidOperationException;

    private SqliteCommand Command(string sql, SqliteTransaction? transaction, (string Name, object? Value)[] parameters)
    {
        var command = _connection.CreateCommand();
        command.CommandText = sql;
        command.Transaction = transaction;
        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, value ?? DBNull.Value);
        }

        return command;
    }
}

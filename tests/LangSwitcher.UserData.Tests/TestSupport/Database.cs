using Microsoft.Data.Sqlite;

namespace LangSwitcher.UserData.Tests.TestSupport;

/// <summary>Direct access to a database file, around the store: to inspect what it wrote and to prepare files.</summary>
internal static class Database
{
    /// <summary>Runs SQL on a database file and returns the first column of every row.</summary>
    internal static List<object?> Query(string path, string sql)
    {
        using SqliteConnection connection = Open(path);
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = sql;
        using SqliteDataReader reader = command.ExecuteReader();
        List<object?> values = [];
        while (reader.Read())
        {
            values.Add(reader.IsDBNull(0) ? null : reader.GetValue(0));
        }

        return values;
    }

    /// <summary>Runs SQL statements on a database file, creating it if needed.</summary>
    internal static void Execute(string path, string sql)
    {
        using SqliteConnection connection = Open(path);
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = sql;
        _ = command.ExecuteNonQuery();
    }

    /// <summary>The names of the tables of a database file, sorted.</summary>
    internal static string[] Tables(string path) =>
        [.. Query(path, "SELECT name FROM sqlite_master WHERE type = 'table' AND name NOT LIKE 'sqlite_%' ORDER BY name").Cast<string>()];

    /// <summary>The names of the columns of a table, in order.</summary>
    internal static string[] Columns(string path, string table) =>
        [.. Query(path, $"SELECT name FROM pragma_table_info('{table}') ORDER BY cid").Cast<string>()];

    private static SqliteConnection Open(string path)
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString());
        connection.Open();
        return connection;
    }
}

using System.Globalization;
using System.IO;
using Microsoft.Data.Sqlite;
using PaletteNudge.Csp;

namespace PaletteNudge.Tools;

/// <summary>도구 파일의 칸 하나.</summary>
internal readonly record struct ToolFileCell(string Table, long RowId, string Column);

/// <summary>도구 파일의 모든 표, 행, 열을 읽어 둔 것. 고치기 전후를 비교해 의도한 값만 바뀌었는지 확인한다(FR-031).</summary>
internal sealed class ToolFileSnapshot
{
    private readonly Dictionary<ToolFileCell, string> _cells = [];

    private ToolFileSnapshot()
    {
    }

    public static ToolFileSnapshot Read(string path) => ToolDatabase.Read(path, Read);

    /// <summary>값이 다르거나 한쪽에만 있는 칸과 이 파일의 값. 이 파일에 없는 칸이면 값이 null이다.</summary>
    public Dictionary<ToolFileCell, string?> DifferencesFrom(ToolFileSnapshot before) =>
        _cells.Keys.Union(before._cells.Keys)
            .Where(cell => _cells.GetValueOrDefault(cell) != before._cells.GetValueOrDefault(cell))
            .ToDictionary(cell => cell, cell => _cells.GetValueOrDefault(cell));

    /// <summary>값을 비교할 수 있는 글자로 바꾼다. 형식이 다르면 다른 값으로 본다.</summary>
    public static string ToText(object value) => value switch
    {
        byte[] bytes => $"BLOB:{Convert.ToHexString(bytes)}",
        _ => string.Create(CultureInfo.InvariantCulture, $"{value.GetType().Name}:{value}"),
    };

    private static ToolFileSnapshot Read(SqliteConnection connection)
    {
        using var transaction = connection.BeginTransaction(deferred: true);
        using var check = connection.CreateCommand();
        check.CommandText = "PRAGMA integrity_check";
        if (check.ExecuteScalar() is not "ok")
        {
            throw new InvalidDataException("도구 파일이 손상되어 있습니다");
        }

        var snapshot = new ToolFileSnapshot();
        // 표의 구조를 적어 둔 sqlite_master도 비교한다
        foreach (var table in ReadTableNames(connection).Prepend("sqlite_master"))
        {
            snapshot.AddTable(connection, table);
        }

        return snapshot;
    }

    private static List<string> ReadTableNames(SqliteConnection connection)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT name FROM sqlite_master WHERE type = 'table'";
        using var reader = command.ExecuteReader();
        var names = new List<string>();
        while (reader.Read())
        {
            names.Add(reader.GetString(0));
        }

        return names;
    }

    private void AddTable(SqliteConnection connection, string table)
    {
        using var command = connection.CreateCommand();
        command.CommandText = $"SELECT rowid, * FROM \"{table.Replace("\"", "\"\"")}\"";
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            var rowId = reader.GetInt64(0);
            for (var column = 1; column < reader.FieldCount; column++)
            {
                _cells[new ToolFileCell(table, rowId, reader.GetName(column))] = ToText(reader.GetValue(column));
            }
        }
    }
}

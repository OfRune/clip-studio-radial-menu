using Microsoft.Data.Sqlite;

namespace PaletteNudge.Csp;

/// <summary>도구 파일(EditImageTool.todb)에 앱이 읽는 표와 열이 있는지 확인한다(FR-017).</summary>
internal static class ToolFileInspector
{
    private const int SqliteNotADatabase = 26;

    private static readonly string[] RequiredColumns =
    [
        "Node.NodeUuid", "Node.NodeNextUuid", "Node.NodeFirstChildUuid", "Node.NodeShortCutKey", "Node.NodeName", "Node.NodeHidden",
        "Manager.RootUuid",
    ];

    public static ToolFileState Inspect(string path)
    {
        try
        {
            return ToolDatabase.Read(path, HasRequiredColumns) ? ToolFileState.Supported : ToolFileState.Unsupported;
        }
        catch (SqliteException e) when (e.SqliteErrorCode == SqliteNotADatabase)
        {
            return ToolFileState.Unsupported;
        }
        catch (Exception e) when (ToolDatabase.IsFailure(e))
        {
            return ToolFileState.Unreadable;
        }
    }

    private static bool HasRequiredColumns(SqliteConnection connection)
    {
        using var command = connection.CreateCommand();
        command.CommandText =
            """
            SELECT 'Node.' || name FROM pragma_table_info('Node')
            UNION ALL
            SELECT 'Manager.' || name FROM pragma_table_info('Manager')
            """;
        using var reader = command.ExecuteReader();
        var columns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        while (reader.Read())
        {
            columns.Add(reader.GetString(0));
        }

        return columns.IsSupersetOf(RequiredColumns);
    }
}

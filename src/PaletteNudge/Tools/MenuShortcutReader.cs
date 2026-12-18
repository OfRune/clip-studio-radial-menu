using System.IO;
using Microsoft.Data.Sqlite;
using PaletteNudge.Csp;

namespace PaletteNudge.Tools;

/// <summary>CSP의 단축키 파일(default.khc)에서 메뉴 명령과 자동 동작이 수정키 없이 쓰는 키를 읽는다(FR-028, FR-002).</summary>
internal static class MenuShortcutReader
{
    /// <summary>키 이름(예: 1, F7)을 돌려준다.</summary>
    /// <exception cref="InvalidDataException">적힌 명령이 하나도 없어 어떤 키를 쓰는지 알 수 없다.</exception>
    public static IReadOnlySet<string> Read(string path) => ReadCommands(path).Keys.ToHashSet(StringComparer.OrdinalIgnoreCase);

    /// <summary>키 이름마다 그 키를 쓰는 명령(예: F2 → cut). 자동 동작은 명령 자리에 고유 ID가 있다.</summary>
    /// <exception cref="InvalidDataException">적힌 명령이 하나도 없어 어떤 키를 쓰는지 알 수 없다.</exception>
    public static IReadOnlyDictionary<string, string> ReadCommands(string path) => ToolDatabase.Read(path, Read);

    private static Dictionary<string, string> Read(SqliteConnection connection)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT IFNULL(shortcut, ''), IFNULL(modifier, 0), IFNULL(menucommand, '') FROM shortcutmenu";
        using var reader = command.ExecuteReader();
        var keys = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var hasCommand = false;
        while (reader.Read())
        {
            hasCommand = true;
            if (reader.GetInt32(1) == 0)
            {
                keys.TryAdd(reader.GetString(0), reader.GetString(2));
            }
        }

        return hasCommand ? keys : throw new InvalidDataException("단축키 파일에 명령이 없습니다");
    }
}

using System.IO;
using Microsoft.Data.Sqlite;
using PaletteNudge.Csp;

namespace PaletteNudge.Tools;

/// <summary>단축키 파일(<c>shortcutmenu</c>)의 한 행. 메뉴 명령이나 자동 동작에 지정된 단축키 하나다.</summary>
/// <param name="Command">메뉴 명령 이름(예: filenew). 자동 동작은 고유 ID다.</param>
/// <param name="KeyName">CSP가 적은 키 이름(예: N, F7, NUM+).</param>
/// <param name="Modifier">수정키 비트. Alt 1, Shift 2, Ctrl 4(csp-findings 5절).</param>
internal sealed record MenuShortcut(string Command, string KeyName, int Modifier)
{
    /// <summary>화면에 보일 글자(예: Ctrl+Alt+Shift+F24).</summary>
    public string DisplayName =>
        $"{((Modifier & 4) != 0 ? "Ctrl+" : "")}{((Modifier & 1) != 0 ? "Alt+" : "")}{((Modifier & 2) != 0 ? "Shift+" : "")}{KeyName}";

    public bool HasSameKeyAs(MenuShortcut other) =>
        Modifier == other.Modifier && KeyName.Equals(other.KeyName, StringComparison.OrdinalIgnoreCase);
}

/// <summary>CSP의 메뉴 명령과 자동 동작에 지정된 단축키를 읽는다.</summary>
internal static class MenuShortcutReader
{
    /// <summary>키 이름(예: 1, F7)을 돌려준다.</summary>
    /// <exception cref="InvalidDataException">적힌 명령이 하나도 없어 어떤 키를 쓰는지 알 수 없다.</exception>
    public static IReadOnlySet<string> Read(string path) => ReadCommands(path).Keys.ToHashSet(StringComparer.OrdinalIgnoreCase);

    /// <summary>키 이름마다 그 키를 쓰는 명령(예: F2 → cut). 자동 동작은 명령 자리에 고유 ID가 있다.</summary>
    /// <exception cref="InvalidDataException">적힌 명령이 하나도 없어 어떤 키를 쓰는지 알 수 없다.</exception>
    public static IReadOnlyDictionary<string, string> ReadCommands(string path) => CommandsOf(ReadAll(path));

    /// <summary>
    /// 단축키가 지정된 모든 행. 수정키가 붙은 단축키도 들어 있다. 사용자가 단축키 설정을 확인한 적이 없어 표가 없으면 CSP의 기본 단축키다.
    /// </summary>
    /// <exception cref="InvalidDataException">적힌 명령이 하나도 없어 어떤 키를 쓰는지 알 수 없다.</exception>
    public static IReadOnlyList<MenuShortcut> ReadAll(string path) => ToolDatabase.Read(path, Read);

    /// <summary>수정키 없이 쓰는 키 이름마다 그 키를 쓰는 첫 명령.</summary>
    public static IReadOnlyDictionary<string, string> CommandsOf(IReadOnlyList<MenuShortcut> shortcuts)
    {
        var keys = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var shortcut in shortcuts.Where(shortcut => shortcut.Modifier == 0))
        {
            keys.TryAdd(shortcut.KeyName, shortcut.Command);
        }

        return keys;
    }

    private static IReadOnlyList<MenuShortcut> Read(SqliteConnection connection)
    {
        using var find = connection.CreateCommand();
        find.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = 'shortcutmenu'";
        if (find.ExecuteScalar() is 0L)
        {
            return DefaultMenuShortcuts.All;
        }

        using var command = connection.CreateCommand();
        command.CommandText = "SELECT IFNULL(shortcut, ''), IFNULL(modifier, 0), IFNULL(menucommand, '') FROM shortcutmenu";
        using var reader = command.ExecuteReader();
        var shortcuts = new List<MenuShortcut>();
        var hasCommand = false;
        while (reader.Read())
        {
            hasCommand = true;
            // 단축키가 없는 명령은 키 자리에 글자 NULL이 들어 있다
            if (reader.GetString(0) is { Length: > 0 } key && key != "NULL")
            {
                shortcuts.Add(new MenuShortcut(reader.GetString(2), key, reader.GetInt32(1)));
            }
        }

        return hasCommand ? shortcuts : throw new InvalidDataException("단축키 파일에 명령이 없습니다");
    }
}

using System.IO;
using Microsoft.Data.Sqlite;
using PaletteNudge.Csp;
using PaletteNudge.Strings;

namespace PaletteNudge.Tools;

internal enum ColorPickKeyState
{
    /// <summary>이미 단축키가 있다. 앱은 바꾸지 않고 그대로 쓴다.</summary>
    Assigned,

    /// <summary>단축키가 없고, 지정할 빈 키가 있다.</summary>
    Assignable,

    /// <summary>단축키가 없고, 지정할 수 있는 키를 모두 다른 명령이 쓴다.</summary>
    NoFreeKey,

    /// <summary>CSP에서 단축키 설정을 확인한 적이 없어 단축키 표가 없다.</summary>
    NoTable,

    /// <summary>표에 화면색 추출 명령이 없다.</summary>
    NoRow,

    /// <summary>파일을 읽지 못했거나 명령이 하나도 없다.</summary>
    Unreadable,
}

/// <summary>CSP의 「편집 > 화면색 추출」 단축키의 상태(ui-ux FR-046, FR-050).</summary>
/// <param name="Shortcut">이미 있는 단축키나 지정할 단축키. 둘 다 없으면 null.</param>
internal sealed record ColorPickKey(ColorPickKeyState State, MenuShortcut? Shortcut = null)
{
    public const string Command = "applicationscreeneyecolorpicker";

    /// <summary>CSP가 단축키 없는 명령의 키 자리에 적는 글자.</summary>
    public const string NoKey = "NULL";

    private const int CtrlAltShift = 7;

    /// <summary>지정할 수 있는 단축키. 앞의 것부터 쓴다.</summary>
    private static readonly IReadOnlyList<MenuShortcut> Candidates =
        [.. Enumerable.Range(13, 12).Reverse().Select(number => new MenuShortcut(Command, $"F{number}", CtrlAltShift))];

    /// <summary>단축키를 없앤 상태.</summary>
    public static MenuShortcut Unassigned { get; } = new(Command, NoKey, 0);

    /// <summary>첫 설정 도움에서 새로 지정하는지.</summary>
    public bool IsChange => State == ColorPickKeyState.Assignable;

    /// <summary>첫 번째로 지정할 키를 다른 명령이 써서 다른 키를 지정하는지.</summary>
    public bool IsAlternative => IsChange && Shortcut != Candidates[0];

    public static string FirstChoiceName => Candidates[0].DisplayName;

    /// <summary>단축키가 없고 지정할 수도 없는 이유. 그렇지 않으면 빈 문자열.</summary>
    public string Problem => State switch
    {
        ColorPickKeyState.NoTable => Ui.Get("colorKey.noTable"),
        ColorPickKeyState.NoRow => Ui.Get("colorKey.noRow"),
        ColorPickKeyState.NoFreeKey => Ui.Get("colorKey.noFreeKey"),
        ColorPickKeyState.Unreadable => Ui.Get("colorKey.unreadable"),
        _ => "",
    };

    /// <summary>단축키 파일에서 상태를 읽고, 단축키가 없으면 지정할 키를 고른다. 파일은 바꾸지 않는다.</summary>
    public static ColorPickKey Read(string path)
    {
        try
        {
            if (!ToolDatabase.Read(path, HasTable))
            {
                return new ColorPickKey(ColorPickKeyState.NoTable);
            }

            var shortcuts = MenuShortcutReader.ReadAll(path);
            if (shortcuts.FirstOrDefault(shortcut => shortcut.Command == Command) is { } assigned)
            {
                return new ColorPickKey(ColorPickKeyState.Assigned, assigned);
            }

            if (ToolDatabase.Read(path, CountRows) != 1)
            {
                return new ColorPickKey(ColorPickKeyState.NoRow);
            }

            return Candidates.FirstOrDefault(candidate => !shortcuts.Any(candidate.HasSameKeyAs)) is { } free
                ? new ColorPickKey(ColorPickKeyState.Assignable, free)
                : new ColorPickKey(ColorPickKeyState.NoFreeKey);
        }
        catch (Exception e) when (ToolDatabase.IsFailure(e) || e is InvalidDataException or InvalidCastException)
        {
            return new ColorPickKey(ColorPickKeyState.Unreadable);
        }
    }

    /// <summary>
    /// 앱이 지정한 단축키를 찾는다. 처음에 단축키가 없었고 지금은 앱이 지정할 수 있는 키일 때만 돌려준다(settings-storage FR-015).
    /// 처음부터 있었거나 사용자가 다른 키로 바꿨으면 null이다.
    /// </summary>
    /// <param name="originalFile">처음 상태로 보관한 단축키 파일.</param>
    public static MenuShortcut? FindAssignedByApp(string originalFile, string currentFile) =>
        Read(currentFile) is { State: ColorPickKeyState.Assigned, Shortcut: { } shortcut }
        && Candidates.Any(shortcut.HasSameKeyAs)
        && Read(originalFile).State is ColorPickKeyState.Assignable or ColorPickKeyState.NoFreeKey or ColorPickKeyState.NoTable or ColorPickKeyState.NoRow
            ? shortcut
            : null;

    private static bool HasTable(SqliteConnection connection) =>
        Count(connection, "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = 'shortcutmenu'") > 0;

    private static long CountRows(SqliteConnection connection) =>
        Count(connection, $"SELECT COUNT(*) FROM shortcutmenu WHERE menucommand = '{Command}'");

    private static long Count(SqliteConnection connection, string sql)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        return (long)command.ExecuteScalar()!;
    }
}

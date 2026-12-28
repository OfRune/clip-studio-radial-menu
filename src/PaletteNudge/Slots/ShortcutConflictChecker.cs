using System.Text.RegularExpressions;
using PaletteNudge.Strings;

namespace PaletteNudge.Slots;

/// <summary>
/// 바로 실행 키가 CSP의 단축키와 겹치는지 확인한다(FR-002). 겹쳐도 막지 않고 알리기만 한다. 수정키가 붙은 CSP 단축키는 겹치지 않는 것으로 본다.
/// CSP가 키를 적는 방법을 모르는 키는 그 부분을 확인하지 못했다고 알리고 지정은 막지 않는다.
/// </summary>
/// <param name="toolKeys">도구와 서브툴이 쓰는 CSP 키 번호와 그 이름.</param>
/// <param name="menuCommands">메뉴 명령과 자동 동작이 수정키 없이 쓰는 키의 이름과 명령. 읽지 못했으면 null.</param>
internal sealed partial class ShortcutConflictChecker(
    IReadOnlyDictionary<int, string> toolKeys, IReadOnlyDictionary<string, string>? menuCommands)
{
    /// <summary>확인하지 못했을 때 사용자가 직접 확인할 곳(FR-002).</summary>
    public static string CheckInCsp => Ui.Get("conflict.checkInCsp");

    public static string NotReadNotice => $"{Ui.Get("conflict.notRead")}. {CheckInCsp}";

    private static string UnknownFunction => Ui.Get("conflict.unknownFunction");

    /// <returns>겹치면 이유(Conflict), 확인하지 못한 부분이 있으면 안내(Notice). 없으면 각각 null과 빈 문자열.</returns>
    public (string? Conflict, string Notice) Check(int virtualKey)
    {
        var menuName = MenuNameOf(virtualKey);
        var toolValue = ToolValueOf(virtualKey);
        if (menuName is not null && menuCommands?.TryGetValue(menuName, out var command) == true)
        {
            return (Describe(DescribeCommand(command)), "");
        }

        if (toolValue is { } value && toolKeys.TryGetValue(value, out var name))
        {
            return (Describe(name.Trim() == "" ? UnknownFunction : Ui.Format("conflict.toolName", name)), "");
        }

        var isMenuUnknown = menuName is null || menuCommands is null;
        var notice = (isMenuUnknown, toolValue is null) switch
        {
            (true, true) => Ui.Get("conflict.unknown.both"),
            (true, false) => menuCommands is null
                ? Ui.Get("conflict.unknown.menuNotRead")
                : Ui.Get("conflict.unknown.menu"),
            (false, true) => Ui.Get("conflict.unknown.tool"),
            _ => "",
        };
        return (null, notice == "" ? "" : $"{notice}. {CheckInCsp}");
    }

    /// <summary>CSP가 메뉴 단축키 파일에 적는 키 이름. 키보드 배열마다 다를 수 있는 기호 키는 모른다.</summary>
    private static string? MenuNameOf(int virtualKey) => virtualKey switch
    {
        >= '0' and <= '9' or >= 'A' and <= 'Z' => $"{(char)virtualKey}",
        >= 0x70 and <= 0x87 => $"F{virtualKey - 0x70 + 1}",
        >= 0x60 and <= 0x69 => $"NUM{virtualKey - 0x60}",
        0x6B => "NUM+",
        0x6D => "NUM-",
        0x21 => "PAGEUP",
        0x22 => "PAGEDOWN",
        0x23 => "END",
        0x24 => "HOME",
        0x2D => "INSERT",
        _ => null,
    };

    /// <summary>CSP가 도구 파일에 적는 키 번호. 확인한 값만 쓴다(csp-findings 5절). 숫자 0과 기호 키는 모른다.</summary>
    private static int? ToolValueOf(int virtualKey) => virtualKey switch
    {
        >= 'A' and <= 'Z' => virtualKey - 'A' + 1,
        >= '1' and <= '9' => virtualKey - '1' + 28,
        >= 0x70 and <= 0x87 => virtualKey - 0x70 + 37,
        _ => null,
    };

    private static string Describe(string function) =>
        Ui.Format("conflict.overlap", function);

    private static string DescribeCommand(string command) =>
        command.Trim() == "" ? UnknownFunction
        : AutoActionId().IsMatch(command) ? Ui.Get("conflict.autoAction")
        : Ui.Format("conflict.menuCommand", command);

    // 자동 동작은 명령 이름 대신 고유 ID가 들어 있다
    [GeneratedRegex("^[{]?[0-9A-Fa-f]{8}-?([0-9A-Fa-f]{4}-?){3}[0-9A-Fa-f]{12}[}]?$")]
    private static partial Regex AutoActionId();
}

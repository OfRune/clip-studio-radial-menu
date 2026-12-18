using System.Text.RegularExpressions;

namespace PaletteNudge.Slots;

/// <summary>
/// 슬롯 키가 CSP의 단축키와 겹치는지 확인한다(FR-002). 겹쳐도 막지 않고 알리기만 한다. 수정키가 붙은 CSP 단축키는 겹치지 않는 것으로 본다.
/// CSP가 키를 적는 방법을 모르는 키는 그 부분을 확인하지 못했다고 알리고 지정은 막지 않는다.
/// </summary>
/// <param name="toolKeys">도구와 서브툴이 쓰는 CSP 키 번호와 그 이름.</param>
/// <param name="menuCommands">메뉴 명령과 자동 동작이 수정키 없이 쓰는 키의 이름과 명령. 읽지 못했으면 null.</param>
internal sealed partial class ShortcutConflictChecker(
    IReadOnlyDictionary<int, string> toolKeys, IReadOnlyDictionary<string, string>? menuCommands)
{
    /// <summary>확인하지 못했을 때 사용자가 직접 확인할 곳(FR-002).</summary>
    public const string CheckInCsp = "CSP의 [파일] → [단축키 설정]에서 이 키를 쓰는지 확인해 주세요";

    public const string NotReadNotice = $"CSP의 단축키를 아직 읽지 못해 겹치는지 확인하지 못했습니다. {CheckInCsp}";

    private const string UnknownFunction = "알 수 없는 기능";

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
            return (Describe(name.Trim() == "" ? UnknownFunction : $"\"{name}\""), "");
        }

        var isMenuUnknown = menuName is null || menuCommands is null;
        var notice = (isMenuUnknown, toolValue is null) switch
        {
            (true, true) => "CSP의 단축키와 겹치는지 확인하지 못했습니다(확인 불가)",
            (true, false) => menuCommands is null
                ? "CSP의 메뉴 단축키를 읽지 못해 메뉴와 겹치는지는 확인하지 못했습니다"
                : "이 키는 CSP의 메뉴와 겹치는지 확인하지 못했습니다(확인 불가)",
            (false, true) => "이 키는 CSP의 서브툴과 겹치는지 확인하지 못했습니다(확인 불가)",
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
        $"CSP의 {function}과(와) 겹칩니다. 앱이 켜져 있는 동안 CSP에서 이 단축키는 쓸 수 없습니다";

    private static string DescribeCommand(string command) =>
        command.Trim() == "" ? UnknownFunction
        : AutoActionId().IsMatch(command) ? "자동 동작"
        : $"메뉴 명령 \"{command}\"";

    // 자동 동작은 명령 이름 대신 고유 ID가 들어 있다
    [GeneratedRegex("^[{]?[0-9A-Fa-f]{8}-?([0-9A-Fa-f]{4}-?){3}[0-9A-Fa-f]{12}[}]?$")]
    private static partial Regex AutoActionId();
}

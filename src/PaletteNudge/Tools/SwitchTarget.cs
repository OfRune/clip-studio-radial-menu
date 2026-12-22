using PaletteNudge.Relay;
using PaletteNudge.Strings;

namespace PaletteNudge.Tools;

internal enum SwitchKind
{
    /// <summary>도구(상위 그룹). CSP는 그 도구에서 마지막에 쓴 서브툴을 고른다.</summary>
    Tool,

    /// <summary>보조 도구 그룹. CSP는 그 그룹에서 마지막에 쓴 서브툴을 고른다.</summary>
    Group,
}

/// <summary>도구·그룹으로 바꾸기 연결의 대상(FR-052). 서브툴은 지정하지 않는다.</summary>
internal sealed record SwitchTarget(SwitchKind Kind, string Uuid)
{
    /// <summary>로그와 설정 파일에 쓰는 연결 종류.</summary>
    public string TypeName => Kind == SwitchKind.Tool ? "tool" : "group";

    /// <summary>화면에 보일 이름. 예: 레이어 이동 (도구)</summary>
    public string DisplayName(string name) =>
        Ui.Format("switch.display", name, Kind == SwitchKind.Tool ? Ui.Get("switch.kind.tool") : Ui.Get("switch.kind.group"));

    /// <summary>CSP가 어떤 서브툴을 고르는지 알리는 문구.</summary>
    public string Notice => Kind == SwitchKind.Tool ? Ui.Get("switch.notice.tool") : Ui.Get("switch.notice.group");
}

/// <param name="HasKey">도구나 그룹에 단축키가 있는지.</param>
/// <param name="Keys">보낼 키 하나. 보낼 수 없으면 null.</param>
/// <param name="Problem">보낼 수 없는 이유. 보낼 수 있으면 빈 문자열.</param>
/// <param name="SharedNotice">다른 도구, 그룹, 서브툴과 같은 키라서 번갈아 선택된다는 안내. 겹치지 않으면 빈 문자열.</param>
internal sealed record SwitchResult(SwitchTarget Target, string Name, bool HasKey, KeySequence? Keys, string Problem, string SharedNotice = "");

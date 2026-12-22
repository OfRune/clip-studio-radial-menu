namespace PaletteNudge.Tools;

/// <summary>CSP의 도구(예: 펜). 목록은 모두 CSP에 보이는 순서다.</summary>
/// <param name="ShortcutKey">도구에 지정된 CSP 자체의 키 번호. 없으면 0.</param>
internal sealed record Tool(string Uuid, string Name, IReadOnlyList<SubToolGroup> Groups, int ShortcutKey = 0);

/// <summary>보조 도구 그룹(예: 펜, 마커). 숨긴 서브툴은 들어 있지 않다.</summary>
/// <param name="ShortcutKey">그룹에 지정된 CSP 자체의 키 번호. 없으면 0.</param>
internal sealed record SubToolGroup(string Uuid, string Name, IReadOnlyList<SubTool> SubTools, int ShortcutKey = 0);

/// <summary>서브툴(예: G펜).</summary>
/// <param name="Uuid">고유 ID. 32자리 16진수.</param>
/// <param name="ShortcutKey">CSP 자체의 키 번호. 단축키가 없으면 0.</param>
internal sealed record SubTool(string Uuid, string Name, int ShortcutKey);

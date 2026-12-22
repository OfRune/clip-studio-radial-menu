namespace PaletteNudge.Features;

internal enum FeatureKind
{
    /// <summary>CSP 메뉴 명령 하나. 사용자의 CSP에 지정된 단축키를 보낸다.</summary>
    Shortcut,

    /// <summary>단축키 기능 여러 개를 순서대로 보낸다(D15). 앱이 고정 목록으로 제공한다.</summary>
    Macro,
}

/// <summary>기능 DB의 항목 하나(shortcut-mapping FR-003).</summary>
/// <param name="Id">항목의 고유 ID. 설정 파일에 저장한다. 예: F0001</param>
/// <param name="Stage">작업 단계. 예: 파일, 레이어</param>
/// <param name="Command">단축키 기능이면 CSP 메뉴 명령(<c>shortcutmenu</c>의 <c>menucommand</c>). 매크로면 빈 문자열.</param>
/// <param name="DefaultKeys">CSP 기본 단축키. 예: <c>Ctrl+N</c>. 사용자의 단축키 파일을 읽지 못했을 때만 쓴다.</param>
/// <param name="Steps">매크로면 순서대로 보낼 단축키 기능의 ID. 단축키 기능이면 비어 있다.</param>
internal sealed record FeatureItem(
    string Id,
    FeatureKind Kind,
    string Stage,
    string Name,
    string Description,
    string Command,
    IReadOnlyList<string> DefaultKeys,
    IReadOnlyList<string> Steps)
{
    /// <summary>사용자 시험에서 기능 고르기 목록의 맨 위에 먼저 보일 기능인지(D13).</summary>
    public bool IsFirst { get; init; }
}

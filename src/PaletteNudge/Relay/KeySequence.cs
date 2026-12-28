using PaletteNudge.Slots;

namespace PaletteNudge.Relay;

/// <summary>CSP로 한 번에 보낼 키 순서.</summary>
/// <param name="Name">이 순서로 고르는 서브툴, 도구, 그룹의 이름이나 키 조합.</param>
/// <param name="VirtualKeys">보낼 순서대로 적은 Windows 가상 키 코드.</param>
internal sealed record KeySequence(string Name, IReadOnlyList<ushort> VirtualKeys)
{
    public const ushort Shift = 0x10;
    public const ushort Ctrl = 0x11;
    public const ushort Alt = 0x12;

    private const ushort F1 = 0x70;
    private const ushort F24 = 0x87;
    private const ushort Slash = 0xBF;

    /// <summary>그룹 안에서 이전 서브툴로 가는 CSP 기본 단축키.</summary>
    public const ushort Comma = 0xBC;

    /// <summary>그룹 안에서 다음 서브툴로 가는 CSP 기본 단축키.</summary>
    public const ushort Period = 0xBE;

    /// <summary>키를 보내는 동안 누르고 있을 수정키. 서브툴을 고를 때는 쓰지 않는다.</summary>
    public IReadOnlyList<ushort> Modifiers { get; init; } = [];

    /// <summary>
    /// 기능(단축키 기능, 매크로)이나 수정키가 붙은 키로 옮기는 서브툴의 단계. 단계마다 수정키가 달라 따로 적고, 키 사이 간격은 단계 사이에 둔다. 단계는 키를 하나씩 가지며
    /// <see cref="VirtualKeys"/>는 단계의 키를 차례로 모은 것이다. 수정키를 단계마다 나눌 필요가 없으면 비어 있다.
    /// </summary>
    public IReadOnlyList<KeySequence> Steps { get; init; } = [];

    /// <summary>로그에 남길 연결 종류(subTool, tool, group, keys, feature). 모르면 빈 문자열.</summary>
    public string LinkType { get; init; } = "";

    /// <summary>로그에 남길 서브툴, 도구, 그룹의 고유 ID나 기능 DB 항목의 ID. 키 조합이면 null.</summary>
    public string? TargetUuid { get; init; }

    /// <summary>
    /// 도구·그룹으로 바꾸는 키가 다른 도구, 그룹, 서브툴과 같은지. 같으면 CSP가 번갈아 고르므로 실제로 고른 항목이 기록과 다를 수 있다.
    /// 도구·그룹 연결이 아니면 null.
    /// </summary>
    public bool? Shared { get; init; }

    /// <summary>화면에 보일 단계의 단축키. 예: <c>Ctrl+A → Ctrl+Shift+T</c>. 단계가 없으면 빈 문자열.</summary>
    public string StepsText => string.Join(" → ", Steps.Select(step => step.Name));

    /// <summary>화면에 보일 키 순서. 예: <c>F13 , ,</c></summary>
    public string KeysText => Steps.Count > 0 ? string.Join(' ', Steps.Select(step => step.Name)) : string.Join(' ', VirtualKeys.Select(key => key switch
    {
        Comma => ",",
        Period => ".",
        >= F1 and <= F24 => $"F{key - F1 + 1}",
        >= '0' and <= '9' or >= 'A' and <= 'Z' => $"{(char)key}",
        Slash => "/",
        _ => new KeyCombination(false, false, false, key).Text,
    }));
}

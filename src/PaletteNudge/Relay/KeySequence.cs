namespace PaletteNudge.Relay;

/// <summary>CSP로 한 번에 보낼 키 순서.</summary>
/// <param name="Name">이 순서로 고르는 서브툴의 이름.</param>
/// <param name="VirtualKeys">보낼 순서대로 적은 Windows 가상 키 코드.</param>
internal sealed record KeySequence(string Name, IReadOnlyList<ushort> VirtualKeys)
{
    public const ushort Shift = 0x10;
    public const ushort Ctrl = 0x11;
    public const ushort Alt = 0x12;

    private const ushort F1 = 0x70;
    private const ushort F24 = 0x87;

    /// <summary>그룹 안에서 이전 서브툴로 가는 CSP 기본 단축키.</summary>
    public const ushort Comma = 0xBC;

    /// <summary>그룹 안에서 다음 서브툴로 가는 CSP 기본 단축키.</summary>
    public const ushort Period = 0xBE;

    /// <summary>키를 보내는 동안 누르고 있을 수정키. 서브툴을 고를 때는 쓰지 않는다.</summary>
    public IReadOnlyList<ushort> Modifiers { get; init; } = [];

    /// <summary>화면에 보일 키 순서. 예: <c>F13 , ,</c></summary>
    public string KeysText => string.Join(' ', VirtualKeys.Select(key => key switch
    {
        Comma => ",",
        Period => ".",
        >= F1 and <= F24 => $"F{key - F1 + 1}",
        _ => $"0x{key:X2}",
    }));
}

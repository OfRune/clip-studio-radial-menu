namespace PaletteNudge.Relay;

/// <summary>CSP로 한 번에 보낼 키 순서. <paramref name="VirtualKeys"/>는 Windows 가상 키 코드다.</summary>
internal sealed record KeySequence(string Name, IReadOnlyList<ushort> VirtualKeys)
{
    private const ushort Digit1 = 0x31;
    private const ushort Comma = 0xBC;
    private const ushort Period = 0xBE;

    /// <summary>
    /// 전송 시험용 고정값. 펜 그룹이 G펜, 리얼 G 펜, 둥근 펜, 스푼펜, 캘리그라피, 거친 펜, DOT PEN 순서이고
    /// DOT PEN의 단축키가 1인 개발 PC를 기준으로 한다. 서브툴 목록을 읽게 되면 없앤다.
    /// </summary>
    public static IReadOnlyList<KeySequence> Samples { get; } =
    [
        new("1 , ,  →  캘리그라피", [Digit1, Comma, Comma]),
        new("1 . .  →  리얼 G 펜", [Digit1, Period, Period]),
        new("1  →  DOT PEN", [Digit1]),
    ];
}

namespace PaletteNudge.Relay;

/// <summary>CSP로 한 번에 보낼 키 순서.</summary>
/// <param name="Name">이 순서로 고르는 서브툴의 이름.</param>
/// <param name="VirtualKeys">보낼 순서대로 적은 Windows 가상 키 코드.</param>
internal sealed record KeySequence(string Name, IReadOnlyList<ushort> VirtualKeys)
{
    /// <summary>그룹 안에서 이전 서브툴로 가는 CSP 기본 단축키.</summary>
    public const ushort Comma = 0xBC;

    /// <summary>그룹 안에서 다음 서브툴로 가는 CSP 기본 단축키.</summary>
    public const ushort Period = 0xBE;

    /// <summary>화면에 보일 키 순서. 예: <c>1 , ,</c></summary>
    public string KeysText => string.Join(' ', VirtualKeys.Select(key => key switch
    {
        Comma => ',',
        Period => '.',
        // 숫자 키의 가상 키 코드는 글자 코드와 같다
        _ => (char)key,
    }));
}

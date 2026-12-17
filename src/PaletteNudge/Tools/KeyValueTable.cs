namespace PaletteNudge.Tools;

/// <summary>기준 키로 쓰는 숫자 키.</summary>
/// <param name="CspValue">CSP가 도구 파일에 적는 자체 키 번호.</param>
/// <param name="IsConfirmed">CSP에서 확인한 값인지. 아니면 앞뒤 값으로 추정했다.</param>
internal sealed record DigitKey(int Digit, int CspValue, bool IsConfirmed)
{
    public ushort VirtualKey => (ushort)('0' + Digit);

    /// <summary>화면에 보일 이름. 추정 값이면 표시를 붙인다.</summary>
    public string Text => IsConfirmed ? $"{Digit}" : $"{Digit}(추정)";
}

/// <summary>CSP의 키 번호와 숫자 키를 잇는 표(FR-028). 서브툴의 기준 키는 숫자 1~0만 쓴다.</summary>
internal static class KeyValueTable
{
    private const int ValueOfZero = 27;

    private static readonly int[] ConfirmedDigits = [1, 9];

    private static readonly Dictionary<int, DigitKey> Digits = Enumerable.Range(0, 10)
        .Select(digit => new DigitKey(digit, ValueOfZero + digit, ConfirmedDigits.Contains(digit)))
        .ToDictionary(key => key.CspValue);

    /// <summary>숫자 키가 아니면 null.</summary>
    public static DigitKey? FindDigit(int cspValue) => Digits.GetValueOrDefault(cspValue);
}

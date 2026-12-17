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

    /// <summary>새로 지정할 때 고르는 순서. 0은 CSP 기본값에서 다른 기능이 쓰므로 마지막에 둔다.</summary>
    public static IReadOnlyList<DigitKey> DigitsToAssign { get; } =
        Digits.Values.OrderBy(key => key.Digit == 0).ThenBy(key => key.Digit).ToList();

    /// <summary>숫자 키가 아니면 null.</summary>
    public static DigitKey? FindDigit(int cspValue) => Digits.GetValueOrDefault(cspValue);

    /// <summary>화면에 보일 키 이름. 확인하지 않은 값에는 추정이라고 적는다.</summary>
    public static string NameOf(int cspValue) => cspValue switch
    {
        >= 1 and <= 26 => $"{(char)('A' + cspValue - 1)}",
        _ when FindDigit(cspValue) is { } digit => digit.Text,
        49 => "F13",
        >= 37 and <= 60 => $"F{cspValue - 36}(추정)",
        90 => "/",
        _ => $"알 수 없는 키({cspValue})",
    };
}

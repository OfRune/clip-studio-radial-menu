using PaletteNudge.Strings;

namespace PaletteNudge.Tools;

/// <summary>서브툴의 기준 키로 쓰는 기능 키(F13~F24, F9~F12).</summary>
/// <param name="Number">F 뒤의 번호.</param>
internal sealed record BaseKey(int Number)
{
    // F1이 CSP 값 37, 가상 키 0x70이고 F24까지 이어진다
    private const int CspValueOfF1 = 37;
    private const int VirtualKeyOfF1 = 0x70;

    public string Name => $"F{Number}";

    /// <summary>CSP가 도구 파일에 적는 자체 키 번호.</summary>
    public int CspValue => CspValueOfF1 + Number - 1;

    public ushort VirtualKey => (ushort)(VirtualKeyOfF1 + Number - 1);

    /// <summary>일반 키보드에 있어 사용자가 직접 누를 수 있는 키(F9~F12). 실수로 누르면 서브툴이 바뀐다.</summary>
    public bool IsPressable => Number <= 12;
}

/// <summary>CSP의 키 번호와 키를 잇는 표(FR-028). 서브툴의 기준 키는 조합키 없는 F13~F24와 F9~F12 16개만 쓴다.</summary>
internal static class KeyValueTable
{
    /// <summary>기준 키 전체. 새로 지정할 때 이 순서로 고른다. 사용자가 누를 일이 없는 F13~F24가 먼저다.</summary>
    public static IReadOnlyList<BaseKey> BaseKeys { get; } =
        [.. Enumerable.Range(13, 12).Concat(Enumerable.Range(9, 4)).Select(number => new BaseKey(number))];

    private static readonly Dictionary<int, BaseKey> ByCspValue = BaseKeys.ToDictionary(key => key.CspValue);

    /// <summary>기준 키가 아니면 null.</summary>
    public static BaseKey? FindBaseKey(int cspValue) => ByCspValue.GetValueOrDefault(cspValue);

    /// <summary>화면에 보일 키 이름. CSP에서 확인하지 않은 값에는 추정이라고 적는다.</summary>
    public static string NameOf(int cspValue) => cspValue switch
    {
        >= 1 and <= 26 => $"{(char)('A' + cspValue - 1)}",
        // 1~9는 28~36, F1~F12는 37~48이다(사용자 확인, 2026-12-18). 0은 아직 추정이다
        >= 28 and <= 36 => $"{cspValue - 27}",
        27 => Ui.Get("keyValue.zeroGuess"),
        >= 37 and <= 48 => $"F{cspValue - 36}",
        90 => "/",
        _ => FindBaseKey(cspValue)?.Name ?? Ui.Format("keyValue.unknown", cspValue),
    };
}

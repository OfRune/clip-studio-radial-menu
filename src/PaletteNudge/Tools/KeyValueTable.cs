using PaletteNudge.Strings;

namespace PaletteNudge.Tools;

/// <summary>서브툴의 기준 키. 앱이 지정하는 F13~F24, F9~F12이거나 사용자가 이미 지정해 둔 단축키다.</summary>
/// <param name="CspValue">CSP가 도구 파일에 적는 자체 키 번호.</param>
/// <param name="VirtualKey">CSP로 보낼 Windows 가상 키 코드.</param>
internal sealed record BaseKey(int CspValue, ushort VirtualKey)
{
    private const int CspValueOfF13 = 49;
    private const int CspValueOfF24 = 60;

    public string Name => KeyValueTable.NameOf(CspValue);

    /// <summary>일반 키보드에 있어 사용자가 직접 누를 수 있는 키(F13~F24가 아닌 키). 실수로 누르면 서브툴이 바뀐다.</summary>
    public bool IsPressable => CspValue is < CspValueOfF13 or > CspValueOfF24;
}

/// <summary>CSP의 키 번호와 키를 잇는 표(FR-028). 앱이 새로 지정하는 기준 키는 조합키 없는 F13~F24와 F9~F12 16개만 쓴다.</summary>
internal static class KeyValueTable
{
    // F1이 CSP 값 37이고 F24까지 이어진다
    private const int CspValueOfF1 = 37;

    /// <summary>앱이 지정하는 기준 키 전체. 이 순서로 고른다. 사용자가 누를 일이 없는 F13~F24가 먼저다.</summary>
    public static IReadOnlyList<BaseKey> BaseKeys { get; } =
        [.. Enumerable.Range(13, 12).Concat(Enumerable.Range(9, 4)).Select(number => FindSendable(CspValueOfF1 + number - 1)!)];

    private static readonly Dictionary<int, BaseKey> ByCspValue = BaseKeys.ToDictionary(key => key.CspValue);

    /// <summary>
    /// 도구나 그룹의 단축키를 보낼 때 쓰는 Windows 가상 키 코드(FR-052). 값을 확인한 키(A~Z, 1~9, F1~F24, /)만 돌려주고,
    /// 추정인 0과 모르는 값은 null이다.
    /// </summary>
    public static ushort? VirtualKeyOf(int cspValue) => cspValue switch
    {
        >= 1 and <= 26 => (ushort)('A' + cspValue - 1),
        >= 28 and <= 36 => (ushort)('1' + cspValue - 28),
        >= 37 and <= 60 => (ushort)(0x70 + cspValue - 37),
        // US와 한국어 키보드의 / 키(VK_OEM_2)
        90 => 0xBF,
        _ => null,
    };

    /// <summary>앱이 보낼 수 있어 기준 키로 쓸 수 있는 키. 값을 확인하지 않은 키면 null.</summary>
    public static BaseKey? FindSendable(int cspValue) =>
        VirtualKeyOf(cspValue) is { } virtualKey ? new BaseKey(cspValue, virtualKey) : null;

    /// <summary>앱이 지정하는 기준 키(F13~F24, F9~F12)가 아니면 null.</summary>
    public static BaseKey? FindBaseKey(int cspValue) => ByCspValue.GetValueOrDefault(cspValue);

    /// <summary>화면에 보일 키 이름. CSP에서 확인하지 않은 값에는 추정이라고 적는다.</summary>
    public static string NameOf(int cspValue) => cspValue switch
    {
        >= 1 and <= 26 => $"{(char)('A' + cspValue - 1)}",
        // 1~9는 28~36, F1~F24는 37~60이다(사용자 확인, 2026-12-18). 0은 아직 추정이다
        >= 28 and <= 36 => $"{cspValue - 27}",
        27 => Ui.Get("keyValue.zeroGuess"),
        >= CspValueOfF1 and <= 60 => $"F{cspValue - CspValueOfF1 + 1}",
        90 => "/",
        _ => Ui.Format("keyValue.unknown", cspValue),
    };
}

using PaletteNudge.Strings;

namespace PaletteNudge.Slots;

/// <summary>슬롯 키로 쓸 수 있는 키인지 가상 키 코드로 판정하는 곳(FR-001). CSP에 할당된 키인지는 보지 않는다.</summary>
internal static class SlotKeyRules
{
    /// <summary>슬롯 키로 쓸 수 없는 이유. 쓸 수 있으면 null.</summary>
    public static string? FindProblem(int virtualKey) => virtualKey switch
    {
        // 1~6은 마우스 버튼이다
        <= 0x06 or > 0xFE => Ui.Get("slotKey.reject.unknown"),
        0x78 or 0x7A => Ui.Get("slotKey.reject.baseKey"),
        0x79 => Ui.Get("slotKey.reject.f10"),
        0x7B => Ui.Get("slotKey.reject.f12"),
        >= 0x7C and <= 0x87 => Ui.Get("slotKey.reject.f13to24"),
        0xBC or 0xBE => Ui.Get("slotKey.reject.commaPeriod"),
        >= 0x10 and <= 0x12 or >= 0xA0 and <= 0xA5 or 0x5B or 0x5C => Ui.Get("slotKey.reject.modifier"),
        0x08 or 0x09 or 0x0D or 0x1B or 0x20 or 0x2E => Ui.Get("slotKey.reject.editing"),
        >= 0x25 and <= 0x28 => Ui.Get("slotKey.reject.arrow"),
        _ => null,
    };

    /// <summary>지정할 수 있지만 사용자가 알아야 할 내용. 없으면 빈 문자열.</summary>
    public static string Describe(int virtualKey) =>
        IsNumpadDigit(virtualKey) ? Ui.Get("slotKey.notice.numLock")
        : TypesCharacter(virtualKey) ? Ui.Get("slotKey.notice.typesCharacter")
        : "";

    /// <summary>
    /// 화면과 설정 파일에 쓰는 키 이름. 흔히 쓰는 영어 키 이름이고(한/영, 한자는 한국어 키보드의 글자 그대로),
    /// 키 조합 연결이 이 이름으로 저장되어 다시 읽히므로 문구 파일로 바꾸지 않는다.
    /// </summary>
    public static string NameOf(int virtualKey) => virtualKey switch
    {
        >= 0x70 and <= 0x87 => $"F{virtualKey - 0x70 + 1}",
        >= '0' and <= '9' or >= 'A' and <= 'Z' => $"{(char)virtualKey}",
        >= 0x60 and <= 0x69 => $"NUM {virtualKey - 0x60}",
        0x6A => "NUM *",
        0x6B => "NUM +",
        0x6D => "NUM -",
        0x6E => "NUM .",
        0x6F => "NUM /",
        0x13 => "Pause",
        0x14 => "CapsLock",
        0x15 => "한/영",
        0x19 => "한자",
        0x21 => "PageUp",
        0x22 => "PageDown",
        0x23 => "End",
        0x24 => "Home",
        0x2D => "Insert",
        0x5D => "Menu",
        0x90 => "NumLock",
        0x91 => "ScrollLock",
        _ when NativeMethods.GetKeyCharacter(virtualKey) is { } character => $"{character}",
        _ => $"Key 0x{virtualKey:X2}",
    };

    private static bool IsNumpadDigit(int virtualKey) => virtualKey is >= 0x60 and <= 0x69 or 0x6E;

    private static bool TypesCharacter(int virtualKey) =>
        virtualKey is >= '0' and <= '9' or >= 'A' and <= 'Z' or >= 0xBA and <= 0xC0 or >= 0xDB and <= 0xDF or 0xE2;
}

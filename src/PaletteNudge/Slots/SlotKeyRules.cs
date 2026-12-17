namespace PaletteNudge.Slots;

/// <summary>슬롯 키로 쓸 수 있는 키인지 가상 키 코드로 판정하는 곳(FR-001). CSP에 할당된 키인지는 보지 않는다.</summary>
internal static class SlotKeyRules
{
    /// <summary>슬롯 키로 쓸 수 없는 이유. 쓸 수 있으면 null.</summary>
    public static string? FindProblem(int virtualKey) => virtualKey switch
    {
        // 1~6은 마우스 버튼이다
        <= 0x06 or > 0xFE => "알 수 없는 키라서 쓸 수 없습니다",
        0x79 => "F10은 Windows가 메뉴를 여는 키라서 쓸 수 없습니다",
        0x7B => "F12는 Windows가 예약한 키라서 쓸 수 없습니다",
        >= 0x7C and <= 0x87 => "F13~F24는 앱이 CSP로 보내는 키라서 쓸 수 없습니다",
        0xBC or 0xBE => ", 와 . 은 앱이 서브툴을 옮길 때 CSP로 보내는 키라서 쓸 수 없습니다",
        >= 0x10 and <= 0x12 or >= 0xA0 and <= 0xA5 or 0x5B or 0x5C => "Ctrl, Alt, Shift, Win은 슬롯 키로 쓸 수 없습니다",
        0x08 or 0x09 or 0x0D or 0x1B or 0x20 or 0x2E => "Esc, Enter, Space, Tab, Backspace, Delete는 CSP와 입력칸에서 쓰는 키라서 쓸 수 없습니다",
        >= 0x25 and <= 0x28 => "방향키는 화면과 선택을 옮기는 키라서 쓸 수 없습니다",
        _ => null,
    };

    /// <summary>지정할 수 있지만 사용자가 알아야 할 내용. 없으면 빈 문자열.</summary>
    public static string Describe(int virtualKey) =>
        IsNumpadDigit(virtualKey) ? "NumLock을 켜야 합니다"
        : TypesCharacter(virtualKey) ? "CSP가 활성인 동안 이 키로 글자나 숫자를 입력할 수 없습니다"
        : "";

    /// <summary>화면에 보일 키 이름.</summary>
    public static string NameOf(int virtualKey) => virtualKey switch
    {
        >= 0x70 and <= 0x87 => $"F{virtualKey - 0x70 + 1}",
        >= '0' and <= '9' or >= 'A' and <= 'Z' => $"{(char)virtualKey}",
        >= 0x60 and <= 0x69 => $"키패드 {virtualKey - 0x60}",
        0x6A => "키패드 *",
        0x6B => "키패드 +",
        0x6D => "키패드 -",
        0x6E => "키패드 .",
        0x6F => "키패드 /",
        0x13 => "Pause",
        0x14 => "CapsLock",
        0x15 => "한/영",
        0x19 => "한자",
        0x21 => "PageUp",
        0x22 => "PageDown",
        0x23 => "End",
        0x24 => "Home",
        0x2D => "Insert",
        0x5D => "메뉴 키",
        0x90 => "NumLock",
        0x91 => "ScrollLock",
        _ when NativeMethods.GetKeyCharacter(virtualKey) is { } character => $"{character}",
        _ => $"키 0x{virtualKey:X2}",
    };

    private static bool IsNumpadDigit(int virtualKey) => virtualKey is >= 0x60 and <= 0x69 or 0x6E;

    private static bool TypesCharacter(int virtualKey) =>
        virtualKey is >= '0' and <= '9' or >= 'A' and <= 'Z' or >= 0xBA and <= 0xC0 or >= 0xDB and <= 0xDF or 0xE2;
}

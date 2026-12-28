namespace PaletteNudge.Features;

/// <summary>CSP 단축키 파일의 키 이름(예: N, F7, NUM+, [)을 Windows 가상 키로 바꾼다.</summary>
internal static class MenuKeyNames
{
    private static readonly Dictionary<string, ushort> Named = new(StringComparer.OrdinalIgnoreCase)
    {
        ["NUM+"] = 0x6B,
        ["NUM-"] = 0x6D,
        ["PAGEUP"] = 0x21,
        ["PAGEDOWN"] = 0x22,
        ["END"] = 0x23,
        ["HOME"] = 0x24,
        ["INSERT"] = 0x2D,
        ["DELETE"] = 0x2E,
        ["BACKSPACE"] = 0x08,
    };

    /// <summary>글자를 입력하는 기호 키(OEM 키)의 가상 키. 어느 글자인지는 키보드 배열마다 다르다.</summary>
    private static readonly int[] SymbolKeys = [.. Enumerable.Range(0xBA, 7), .. Enumerable.Range(0xDB, 5), 0xE2];

    /// <summary>
    /// CSP의 기본 단축키는 일본어 키보드의 키 이름으로 적혀 있다. 한국어와 영문 키보드에서 Shift를 눌러야 나오는 기호는
    /// 일본어 키보드에서 그 글자가 적힌 키의 가상 키로 보낸다.
    /// </summary>
    private static readonly Dictionary<char, ushort> JapaneseKeys = new() { ['^'] = 0xDE, ['@'] = 0xC0, [':'] = 0xBA, [','] = 0xBC, ['.'] = 0xBE };

    /// <summary>
    /// 키 이름에 맞는 가상 키. 기호는 지금 키보드 배열에서 그 글자를 입력하는 키를 찾고, 없으면 일본어 키보드의 키를 쓴다.
    /// 모르는 이름이면 null.
    /// </summary>
    /// <param name="characterOf">가상 키가 수정키 없이 입력하는 글자. 없으면 null.</param>
    public static ushort? ToVirtualKey(string name, Func<int, char?> characterOf)
    {
        if (Named.TryGetValue(name, out var named))
        {
            return named;
        }

        if (name.Length == 1 && char.ToUpperInvariant(name[0]) is var letter and (>= 'A' and <= 'Z' or >= '0' and <= '9'))
        {
            return letter;
        }

        if (name.Length is 2 or 3 && (name[0] is 'F' or 'f') && int.TryParse(name[1..], out var number) && number is >= 1 and <= 24)
        {
            return (ushort)(0x70 + number - 1);
        }

        if (name.Length == 4 && name.StartsWith("NUM", StringComparison.OrdinalIgnoreCase) && name[3] is >= '0' and <= '9')
        {
            return (ushort)(0x60 + name[3] - '0');
        }

        if (name.Length != 1)
        {
            return null;
        }

        return SymbolKeys.FirstOrDefault(key => characterOf(key) == name[0]) is var symbol and not 0
            ? (ushort)symbol
            : JapaneseKeys.TryGetValue(name[0], out var japanese) ? japanese : null;
    }
}

using PaletteNudge.Relay;
using PaletteNudge.Strings;

namespace PaletteNudge.Slots;

/// <summary>CSP의 기능에 지정된 단축키. 키 하나이거나 Ctrl, Shift, Alt와 키 하나를 합친 것이다(FR-003).</summary>
internal sealed record KeyCombination(bool Ctrl, bool Shift, bool Alt, ushort VirtualKey)
{
    private static readonly Dictionary<int, string> SpecialNames = new()
    {
        [0x08] = "Backspace",
        [0x09] = "Tab",
        [0x0D] = "Enter",
        [0x1B] = "Esc",
        [0x20] = "Space",
        [0x25] = "Left",
        [0x26] = "Up",
        [0x27] = "Right",
        [0x28] = "Down",
        [0x2E] = "Delete",
    };

    /// <summary>2026-12-19 전에 저장한 키 이름. 설정 파일의 키 조합을 계속 읽고, 다음에 저장할 때 새 이름으로 적는다.</summary>
    private static readonly Dictionary<string, int> OldNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ["왼쪽"] = 0x25,
        ["위"] = 0x26,
        ["오른쪽"] = 0x27,
        ["아래"] = 0x28,
        ["키패드 *"] = 0x6A,
        ["키패드 -"] = 0x6D,
        ["키패드 ."] = 0x6E,
        ["키패드 /"] = 0x6F,
    };

    /// <summary>화면과 설정 파일에 쓰는 글자. 예: <c>Ctrl+Shift+F13</c></summary>
    public string Text => $"{(Ctrl ? "Ctrl+" : "")}{(Shift ? "Shift+" : "")}{(Alt ? "Alt+" : "")}{NameOf(VirtualKey)}";

    public bool HasModifier => Ctrl || Shift || Alt;

    /// <summary>일반 키보드로 누를 수 없는 F13~F24도 정할 수 있게 글자로 적은 조합을 읽는다.</summary>
    /// <param name="problem">읽지 못한 이유. 읽었으면 빈 문자열.</param>
    public static KeyCombination? Parse(string text, out string problem)
    {
        var parts = text.Split('+', StringSplitOptions.TrimEntries);
        var modifiers = parts[..^1].Select(part => part.ToUpperInvariant()).ToList();
        problem = parts[^1] == "" ? Ui.Get("combination.problem.noKey")
            : modifiers.Any(part => part is not ("CTRL" or "SHIFT" or "ALT")) ? Ui.Get("combination.problem.modifier")
            : modifiers.Distinct().Count() != modifiers.Count ? Ui.Get("combination.problem.duplicate")
            : "";
        if (problem != "")
        {
            return null;
        }

        if (FindKey(parts[^1]) is not { } key)
        {
            problem = Ui.Format("combination.problem.unknownKey", parts[^1]);
            return null;
        }

        return new KeyCombination(modifiers.Contains("CTRL"), modifiers.Contains("SHIFT"), modifiers.Contains("ALT"), key);
    }

    public KeySequence ToSequence()
    {
        var modifiers = new List<ushort>();
        if (Ctrl)
        {
            modifiers.Add(KeySequence.Ctrl);
        }

        if (Shift)
        {
            modifiers.Add(KeySequence.Shift);
        }

        if (Alt)
        {
            modifiers.Add(KeySequence.Alt);
        }

        return new KeySequence(Text, [VirtualKey]) { Modifiers = modifiers, LinkType = "keys" };
    }

    private static ushort? FindKey(string name)
    {
        if (OldNames.TryGetValue(name, out var old))
        {
            return (ushort)old;
        }

        if (name.StartsWith("키패드 ", StringComparison.Ordinal) && name.Length == 5 && name[4] is >= '0' and <= '9')
        {
            return (ushort)(0x60 + name[4] - '0');
        }

        for (var key = 0x08; key <= 0xFE; key++)
        {
            if (CanSend(key) && NameOf(key).Equals(name, StringComparison.OrdinalIgnoreCase))
            {
                return (ushort)key;
            }
        }

        return null;
    }

    /// <summary>수정키와, 누르면 키보드 상태가 바뀌는 키(CapsLock, 한/영, NumLock 등)는 보내지 않는다.</summary>
    private static bool CanSend(int key) =>
        key is not (>= 0x10 and <= 0x1A or >= 0x1C and <= 0x1F or >= 0x5B and <= 0x5F or 0x90 or 0x91 or >= 0xA0 and <= 0xA5);

    private static string NameOf(int key) => SpecialNames.GetValueOrDefault(key) ?? SlotKeyRules.NameOf(key);
}

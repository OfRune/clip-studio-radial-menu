using System.Text.RegularExpressions;
using PaletteNudge.Slots;
using PaletteNudge.Strings;
using PaletteNudge.Tools;

namespace PaletteNudge.Features;

/// <param name="Keys">보낼 단축키. 보낼 수 없으면 null.</param>
/// <param name="Problem">보낼 수 없는 이유. 보낼 수 있으면 빈 문자열.</param>
internal sealed record FeatureKeyResult(KeyCombination? Keys, string Problem);

/// <summary>
/// 기능 DB의 단축키 기능을 사용자의 CSP에서 보낼 단축키로 바꾼다(D14). 사용자의 단축키 파일에 적힌 단축키를 쓰고,
/// 파일을 읽지 못했으면 기능 DB의 CSP 기본 단축키를 쓴다. 단축키가 여럿이면 앱이 보낼 수 있는 첫 단축키를 쓴다.
/// </summary>
/// <param name="shortcuts">사용자의 단축키 파일에서 읽은 모든 행. 읽지 못했으면 null.</param>
/// <param name="characterOf">가상 키가 입력하는 글자. 기호 키를 찾을 때 쓴다.</param>
internal sealed partial class FeatureKeys(IReadOnlyList<MenuShortcut>? shortcuts, Func<int, char?> characterOf)
{
    private const int AltBit = 1;
    private const int ShiftBit = 2;
    private const int CtrlBit = 4;

    private readonly ILookup<string, MenuShortcut>? _byCommand = shortcuts?.ToLookup(shortcut => shortcut.Command, StringComparer.OrdinalIgnoreCase);

    public static FeatureKeys ForWindows(IReadOnlyList<MenuShortcut>? shortcuts) => new(shortcuts, NativeMethods.GetKeyCharacter);

    /// <summary>사용자의 단축키 파일을 읽지 못해 CSP 기본 단축키를 쓰는지.</summary>
    public bool UsesDefaults => _byCommand is null;

    /// <summary>단축키 기능 하나의 단축키.</summary>
    public FeatureKeyResult Resolve(FeatureItem item)
    {
        var candidates = _byCommand is { } byCommand
            ? [.. byCommand[item.Command].Select(shortcut => (shortcut.KeyName, shortcut.Modifier))]
            : item.DefaultKeys.Select(ParseDefault).ToList();
        if (candidates.Count == 0)
        {
            return new FeatureKeyResult(null, Ui.Get("feature.problem.noKey"));
        }

        foreach (var (name, modifier) in candidates)
        {
            if (MenuKeyNames.ToVirtualKey(name, characterOf) is { } key)
            {
                return new FeatureKeyResult(
                    new KeyCombination((modifier & CtrlBit) != 0, (modifier & ShiftBit) != 0, (modifier & AltBit) != 0, key), "");
            }
        }

        return new FeatureKeyResult(null, Ui.Format("feature.problem.unknownKey", candidates[0].KeyName));
    }

    /// <summary>기능 DB에 적은 기본 단축키(예: Ctrl+Shift+S, Ctrl+NUM+)를 키 이름과 수정키 비트로 나눈다.</summary>
    private static (string KeyName, int Modifier) ParseDefault(string text)
    {
        var match = ModifierPrefix().Match(text);
        var modifier = 0;
        foreach (Capture capture in match.Groups["mod"].Captures)
        {
            modifier |= capture.Value.ToUpperInvariant() switch
            {
                "CTRL" => CtrlBit,
                "SHIFT" => ShiftBit,
                _ => AltBit,
            };
        }

        return (text[match.Length..], modifier);
    }

    [GeneratedRegex(@"^(?:(?<mod>Ctrl|Shift|Alt)\+)*", RegexOptions.IgnoreCase)]
    private static partial Regex ModifierPrefix();
}

using System.Text.RegularExpressions;
using PaletteNudge.Relay;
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
            if (ToCombination(name, modifier, characterOf) is { } keys)
            {
                return new FeatureKeyResult(keys, "");
            }
        }

        return new FeatureKeyResult(null, Ui.Format("feature.problem.unknownKey", candidates[0].KeyName));
    }

    /// <summary>CSP 단축키 파일의 키 이름과 수정키 비트를 보낼 키로 바꾼다. 모르는 키면 null.</summary>
    public static KeyCombination? ToCombination(string keyName, int modifier, Func<int, char?> characterOf) =>
        MenuKeyNames.ToVirtualKey(keyName, characterOf) is { } key
            ? new KeyCombination((modifier & CtrlBit) != 0, (modifier & ShiftBit) != 0, (modifier & AltBit) != 0, key)
            : null;

    /// <summary>
    /// 기능을 CSP로 보낼 키 순서로 바꾼다. 매크로는 단계마다 단축키를 찾고, 하나라도 보낼 수 없으면 그 단계와 이유를 알린다.
    /// </summary>
    /// <param name="db">매크로 단계의 단축키 기능을 찾을 기능 DB.</param>
    public (KeySequence? Sequence, string Problem) ToSequence(FeatureItem item, FeatureDb db)
    {
        if (item.Kind == FeatureKind.Shortcut)
        {
            var result = Resolve(item);
            return result.Keys is { } keys ? (Combine(item, [keys.ToSequence()]), "") : (null, result.Problem);
        }

        var steps = new List<KeySequence>();
        foreach (var id in item.Steps)
        {
            if (db.Find(id) is not { Kind: FeatureKind.Shortcut } step)
            {
                return (null, Ui.Format("feature.problem.stepMissing", id));
            }

            var result = Resolve(step);
            if (result.Keys is not { } keys)
            {
                return (null, Ui.Format("feature.problem.step", step.Name, result.Problem));
            }

            steps.Add(keys.ToSequence());
        }

        return steps.Count == 0
            ? (null, Ui.Get("feature.problem.noStep"))
            : (Combine(item, steps), "");
    }

    /// <summary>단축키 기능도 단계 하나로 적어, 단계마다 수정키와 키를 보이고 보내는 방법을 매크로와 같게 한다.</summary>
    private static KeySequence Combine(FeatureItem item, IReadOnlyList<KeySequence> steps) =>
        new(item.Name, [.. steps.SelectMany(step => step.VirtualKeys)]) { Steps = steps, LinkType = "feature", TargetUuid = item.Id };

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

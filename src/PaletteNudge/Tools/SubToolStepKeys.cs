using PaletteNudge.Features;
using PaletteNudge.Relay;
using PaletteNudge.Slots;
using PaletteNudge.Strings;

namespace PaletteNudge.Tools;

/// <summary>그룹 안에서 앞뒤 서브툴로 가는 CSP의 단축키(이전 보조 도구, 다음 보조 도구). 사용자가 CSP에서 바꾸면 그 키를 쓴다(FR-029).</summary>
/// <param name="Previous">이전 서브툴로 가는 키. 단축키가 없거나 앱이 보낼 수 없으면 null.</param>
/// <param name="Next">다음 서브툴로 가는 키. 단축키가 없거나 앱이 보낼 수 없으면 null.</param>
internal sealed record SubToolStepKeys(KeyCombination? Previous, KeyCombination? Next)
{
    private const string PreviousCommand = "subtoolprevioussubtool";
    private const string NextCommand = "subtoolnextsubtool";

    /// <summary>CSP의 기본 단축키.</summary>
    public static SubToolStepKeys Default { get; } =
        new(new KeyCombination(false, false, false, KeySequence.Comma), new KeyCombination(false, false, false, KeySequence.Period));

    /// <param name="shortcuts">사용자의 단축키 파일에서 읽은 모든 행. 읽지 못했으면 null이고 기본 단축키를 쓴다.</param>
    public static SubToolStepKeys ForWindows(IReadOnlyList<MenuShortcut>? shortcuts) => From(shortcuts, NativeMethods.GetKeyCharacter);

    /// <param name="characterOf">가상 키가 입력하는 글자. 기호 키를 찾을 때 쓴다.</param>
    public static SubToolStepKeys From(IReadOnlyList<MenuShortcut>? shortcuts, Func<int, char?> characterOf) =>
        shortcuts is null ? Default : new(Find(shortcuts, PreviousCommand, characterOf), Find(shortcuts, NextCommand, characterOf));

    /// <summary>앱이 받는 키를 빼고 나서 옮길 키가 없을 때 알릴 이유. CSP에 단축키가 없는 것과 앱이 받는 키와 겹치는 것을 구분한다.</summary>
    public string ProblemText => this is { Previous: null, Next: null } ? Ui.Get("sequence.noStepKey") : Ui.Get("sequence.stepKeyOverlap");

    /// <summary>앱이 바로 실행 키와 세트 키로 받는 키를 뺀다. 보내면 CSP로 가지 않고 앱이 다시 받는다.</summary>
    public SubToolStepKeys Without(IReadOnlySet<int> appKeys) => new(Without(Previous, appKeys), Without(Next, appKeys));

    private static KeyCombination? Without(KeyCombination? keys, IReadOnlySet<int> appKeys) =>
        keys is { HasModifier: false } && appKeys.Contains(keys.VirtualKey) ? null : keys;

    /// <summary>단축키가 여럿이면 수정키가 없는 것을 먼저 쓴다.</summary>
    private static KeyCombination? Find(IReadOnlyList<MenuShortcut> shortcuts, string command, Func<int, char?> characterOf) => shortcuts
        .Where(shortcut => shortcut.Command.Equals(command, StringComparison.OrdinalIgnoreCase))
        .OrderBy(shortcut => shortcut.Modifier != 0)
        .Select(shortcut => FeatureKeys.ToCombination(shortcut.KeyName, shortcut.Modifier, characterOf))
        .FirstOrDefault(keys => keys is not null);
}

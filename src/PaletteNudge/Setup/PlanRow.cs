using PaletteNudge.Tools;
using PaletteNudge.Strings;

namespace PaletteNudge.Setup;

/// <summary>확인 화면의 그룹 하나.</summary>
/// <param name="Title">도구와 그룹 이름.</param>
/// <param name="Summary">기준 서브툴과 키. 정할 수 없으면 그 이유.</param>
/// <param name="Warning">없어지는 기존 키. 없으면 빈 문자열.</param>
/// <param name="Sequences">서브툴마다 고르는 데 보낼 키 순서.</param>
/// <param name="Notice">새로 지정할 키를 사용자가 직접 누를 수 있으면 그 안내. 없으면 빈 문자열.</param>
internal sealed record PlanRow(
    string GroupUuid, string Title, string Summary, string Warning, IReadOnlyList<string> Sequences, string Notice = "")
{
    /// <summary>기존 키가 없어지는 그룹은 여기서 뺄 수 있다.</summary>
    public bool CanExclude => Warning != "";

    public bool HasSequences => Sequences.Count > 0;

    public string ExcludeName => Ui.Format("setup.excludeName", Title);

    public string SequencesName => Ui.Format("setup.sequencesName", Title);

    /// <summary>화면색 추출 단축키의 줄. 이미 단축키가 있으면 바꿀 것이 없어 null이다.</summary>
    public static PlanRow? Create(ColorPickKey key) => key switch
    {
        { State: ColorPickKeyState.Assigned } => null,
        { State: ColorPickKeyState.NoTable } => new PlanRow("", Ui.Get("colorKey.title"), key.Problem, "", []),
        { IsChange: true, Shortcut: { } shortcut } => new PlanRow(
            "",
            Ui.Get("colorKey.title"),
            Ui.Format("colorKey.assign", shortcut.DisplayName),
            "",
            [],
            key.IsAlternative ? Ui.Format("colorKey.alternative", ColorPickKey.FirstChoiceName, shortcut.KeyName) : ""),
        _ => new PlanRow("", Ui.Get("colorKey.title"), Ui.Format("setup.skipped", key.Problem), "", []),
    };

    /// <param name="stepKeys">앞뒤 서브툴로 가는 CSP의 단축키.</param>
    /// <param name="appKeys">앱이 바로 실행 키와 세트 키로 받는 가상 키 코드. 서브툴을 옮기는 데 쓰지 않는다.</param>
    public static PlanRow Create(BaseKeyPlanItem item, SubToolStepKeys stepKeys, IReadOnlySet<int> appKeys)
    {
        var usable = stepKeys.Without(appKeys);
        var title = $"{item.ToolName} › {item.Group.Name}";
        if (item.Base is not { } start)
        {
            return new PlanRow(item.Group.Uuid, title, Ui.Format("setup.skipped", item.Problem), "", []);
        }

        var place = Ui.Format("setup.place", start.Index + 1, start.SubTool.Name);
        return new PlanRow(
            item.Group.Uuid,
            title,
            item.IsChange ? Ui.Format("setup.assign", place, start.Key.Name) : Ui.Format("setup.keep", place, start.Key.Name),
            item.ReplacedKey == "" ? "" : Ui.Format("setup.replaced", item.ReplacedKey),
            item.Group.SubTools
                .Select((subTool, index) =>
                    $"{subTool.Name}: {KeySequenceBuilder.Build(item.Group.SubTools, start, index, usable)?.KeysText ?? stepKeys.ProblemText}")
                .ToList(),
            item.IsChange && start.Key.IsPressable ? Ui.Format("setup.pressableKey", start.Key.Name) : "");
    }
}

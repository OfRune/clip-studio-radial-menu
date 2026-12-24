using PaletteNudge.Logging;
using PaletteNudge.Strings;
using PaletteNudge.Tools;

namespace PaletteNudge.Setup;

/// <summary>CSP의 단축키를 앱을 처음 실행했을 때의 값으로 되돌리는 화면(settings-storage FR-015).</summary>
internal sealed class KeyRestoreViewModel : KeyEditViewModel
{
    private readonly Func<KeyRestorePlan> _createPlan;
    private readonly Func<KeyRestorePlan, ToolWriteResult> _restore;
    private KeyRestorePlan _plan;

    /// <param name="createPlan">보관한 파일과 지금 파일을 읽어 계획을 세운다.</param>
    /// <param name="restore">확인한 계획을 CSP 파일에 적는다.</param>
    public KeyRestoreViewModel(
        Func<KeyRestorePlan> createPlan, Func<bool> isCspRunning, Func<KeyRestorePlan, ToolWriteResult> restore, ILog log)
        : base(isCspRunning, log)
    {
        (_createPlan, _restore, _plan) = (createPlan, restore, createPlan());
        ShowPlan("");
    }

    public override string Title => Ui.Get("restore.title");

    public override string HeadlineText => Ui.Get("restore.headline");

    public override string IntroText => Ui.Get("restore.intro");

    public override string ApplyText => Ui.Get("restore.apply");

    protected override string DoneText => Ui.Get("restore.done");

    protected override bool HasChanges => _plan.Problem == "" && _plan.Items.Count > 0;

    /// <summary>CSP에 앱의 기준 키가 하나도 없으면 되돌릴 것이 없다는 문구를, 있으면 빈 문자열을 돌려준다(app-ui FR-060).</summary>
    public static string FindNothingToRestore(ToolReadResult read) =>
        read.Tools.SelectMany(tool => tool.Groups).SelectMany(group => group.SubTools).Any(subTool => KeyValueTable.FindBaseKey(subTool.ShortcutKey) is not null)
            ? ""
            : Ui.Get("restore.noBaseKeys");

    protected override IReadOnlyList<string> DescribeChanges() => [.. _plan.Items.Select(item => $"{item.Name}: {ChangeOf(item)}")];

    protected override ToolWriteResult Apply() => _restore(_plan);

    protected override void ReadAgain() => _plan = _createPlan();

    protected override void ShowPlan(string notice) => ShowConfirm(
        [.. _plan.Items.Select(item => new PlanRow(item.Uuid, item.Name, ChangeOf(item), "", []))],
        _plan.Problem != "" ? _plan.Problem
        : _plan.Items.Count == 0 ? Ui.Get("restore.nothingToDo")
        : notice);

    private static string ChangeOf(KeyRestoreItem item) => Ui.Format("restore.change", NameOf(item.CurrentKey), NameOf(item.OriginalKey ?? 0));

    private static string NameOf(int key) => key == 0 ? Ui.Get("restore.noKey") : KeyValueTable.NameOf(key);
}

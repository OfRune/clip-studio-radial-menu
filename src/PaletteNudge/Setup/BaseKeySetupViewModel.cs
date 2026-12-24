using PaletteNudge.Logging;
using PaletteNudge.Strings;
using PaletteNudge.Tools;

namespace PaletteNudge.Setup;

/// <summary>첫 설정 도움(FR-031, FR-046). 그룹을 고르는 단계 없이 바뀔 내용 확인에서 시작한다.</summary>
internal sealed class BaseKeySetupViewModel : KeyEditViewModel
{
    private readonly Func<(ToolReadResult Read, IReadOnlySet<string> MenuKeys)> _readAgain;
    private readonly Func<BaseKeyPlan, ToolWriteResult> _apply;
    private readonly IReadOnlyList<string> _groupUuids;
    private readonly HashSet<string> _excluded = [];

    private ToolReadResult _read;
    private IReadOnlySet<string>? _menuKeys;
    private BaseKeyPlan _plan = new([], "");

    /// <param name="read">지금 읽어 둔 도구 목록.</param>
    /// <param name="menuKeys">메뉴 명령과 자동 동작이 수정키 없이 쓰는 키의 이름. 읽지 못했으면 null.</param>
    /// <param name="groupUuids">기준 키를 지정할 그룹. 이 순서로 키를 나눠 준다. CSP에 없는 그룹은 건너뛴다.</param>
    /// <param name="readAgain">도구 목록과 메뉴 키를 파일에서 다시 읽는다.</param>
    /// <param name="apply">확인한 계획을 CSP 파일에 적는다.</param>
    public BaseKeySetupViewModel(
        ToolReadResult read,
        IReadOnlySet<string>? menuKeys,
        IReadOnlyList<string> groupUuids,
        Func<(ToolReadResult Read, IReadOnlySet<string> MenuKeys)> readAgain,
        Func<bool> isCspRunning,
        Func<BaseKeyPlan, ToolWriteResult> apply,
        ILog log)
        : base(isCspRunning, log)
    {
        (_readAgain, _apply) = (readAgain, apply);
        (_read, _menuKeys, _groupUuids) = (read, menuKeys, groupUuids);
        ShowPlan("");
    }

    public override string Title => Ui.Get("setup.title");

    public override string HeadlineText => Ui.Get("setup.headline");

    public override string IntroText => Ui.Get("setup.confirmIntro");

    public override string ApplyText => Ui.Get("setup.apply");

    protected override string DoneText => Ui.Get("setup.done");

    protected override bool HasChanges => _plan.Problem == "" && _plan.Items.Any(item => item.IsChange);

    /// <summary>기존 키가 없어지는 그룹을 빼고 계획을 다시 세운다.</summary>
    public void Exclude(string groupUuid)
    {
        if (!IsConfirming)
        {
            return;
        }

        _excluded.Add(groupUuid);
        ShowPlan("");
    }

    protected override IReadOnlyList<string> DescribeChanges() =>
        [.. _plan.Items.Where(item => item.IsChange).Select(PlanRow.Create).Select(row => $"{row.Title}: {row.Summary}")];

    protected override ToolWriteResult Apply() => _apply(_plan);

    protected override void ReadAgain() => (_read, _menuKeys) = _readAgain();

    protected override void ShowPlan(string notice)
    {
        _plan = BaseKeyPlanner.Plan(_read, _menuKeys, _groupUuids.Where(uuid => !_excluded.Contains(uuid)).ToList());
        ShowConfirm(
            _plan.Items.Select(PlanRow.Create).ToList(),
            _plan.Problem != "" ? _plan.Problem
            : _plan.Items.Count == 0 ? Ui.Get("setup.noGroups")
            : notice != "" ? notice
            : HasChanges ? ""
            : Ui.Get("setup.nothingToDo"));
    }
}

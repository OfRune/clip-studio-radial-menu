using System.IO;
using PaletteNudge.Csp;
using PaletteNudge.Logging;
using PaletteNudge.Strings;
using PaletteNudge.Tools;

namespace PaletteNudge.Setup;

/// <summary>첫 설정 도움이 계획을 세우는 데 쓰는 CSP의 지금 상태.</summary>
/// <param name="MenuKeys">메뉴 명령과 자동 동작이 수정키 없이 쓰는 키의 이름. 읽지 못했으면 null.</param>
/// <param name="ColorKey">화면색 추출 단축키의 상태. 이번에 지정하지 않으면 null.</param>
/// <param name="AppKeys">앱이 바로 실행 키와 세트 키로 받는 가상 키 코드. 없으면 null.</param>
/// <param name="StepKeys">앞뒤 서브툴로 가는 CSP의 단축키. null이면 CSP의 기본 단축키다.</param>
internal sealed record SetupSource(
    ToolReadResult Read,
    IReadOnlySet<string>? MenuKeys,
    ColorPickKey? ColorKey = null,
    IReadOnlySet<int>? AppKeys = null,
    SubToolStepKeys? StepKeys = null);

/// <summary>첫 설정 도움(FR-031, FR-046). 그룹을 고르는 단계 없이 바뀔 내용 확인에서 시작한다.</summary>
internal sealed class BaseKeySetupViewModel : KeyEditViewModel
{
    private readonly Func<SetupSource> _readAgain;
    private readonly Func<BaseKeyPlan, ToolWriteResult> _apply;
    private readonly IReadOnlyList<string> _groupUuids;
    private readonly HashSet<string> _excluded = [];

    private SetupSource _source;
    private bool _isRefreshing;
    private BaseKeyPlan _plan = new([], "");

    /// <param name="source">지금 읽어 둔 CSP의 상태.</param>
    /// <param name="groupUuids">기준 키를 지정할 그룹. 이 순서로 키를 나눠 준다. CSP에 없는 그룹은 건너뛴다.</param>
    /// <param name="readAgain">CSP의 상태를 파일에서 다시 읽는다.</param>
    /// <param name="apply">확인한 계획을 CSP 파일에 적는다.</param>
    public BaseKeySetupViewModel(
        SetupSource source,
        IReadOnlyList<string> groupUuids,
        Func<SetupSource> readAgain,
        Func<bool> isCspRunning,
        Func<BaseKeyPlan, ToolWriteResult> apply,
        ILog log)
        : base(isCspRunning, log)
    {
        (_readAgain, _apply) = (readAgain, apply);
        (_source, _groupUuids) = (source, groupUuids);
        ShowPlan("");
    }

    public override string Title => Ui.Get("setup.title");

    public override string HeadlineText => Ui.Get("setup.headline");

    public override string IntroText => Ui.Get("setup.confirmIntro");

    public override string ApplyText => Ui.Get("setup.apply");

    /// <summary>모든 그룹에 쓸 수 있는 기준 키가 있고 화면색 추출 단축키도 있어, 고치거나 알릴 것이 없는지(FR-031).</summary>
    public bool IsAlreadyDone =>
        _plan is { Problem: "", Items.Count: > 0, ColorKey.State: ColorPickKeyState.Assigned }
        && _plan.Items.All(item => item is { Base: not null, IsChange: false });

    protected override string DoneText => Ui.Get("setup.done");

    /// <summary>펜 버튼으로 원을 여는 방법(ui-ux FR-046).</summary>
    protected override string GuideText => Ui.Get("setup.setKeyGuide");

    protected override bool HasChanges => _plan.HasChanges;

    protected override string SkippedText =>
        _plan.ColorKey is { Problem: { Length: > 0 } problem } ? Ui.Format("colorKey.skipped", problem) : "";

    private bool IsWaitingForTable => IsConfirming && !HasChanges && _plan is { Problem: "", ColorKey.State: ColorPickKeyState.NoTable };

    /// <summary>지정할 기준 키 없이 단축키 표만 기다리는 중이면, 표가 생겼는지 보고 계획을 다시 세운다.</summary>
    public override async Task RefreshAsync()
    {
        if (_isRefreshing || !IsWaitingForTable)
        {
            return;
        }

        _isRefreshing = true;
        try
        {
            var source = await Task.Run(_readAgain);
            if (IsWaitingForTable && source.ColorKey != _source.ColorKey)
            {
                _source = source;
                ShowPlan("");
            }
        }
        catch (Exception e) when (ToolDatabase.IsFailure(e) || e is InvalidDataException)
        {
            // CSP가 저장하는 중이면 읽지 못할 수 있다. 다음에 다시 확인한다
        }
        finally
        {
            _isRefreshing = false;
        }
    }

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
    [
        .. _plan.Items.Where(item => item.IsChange).Select(CreateRow)
            .Concat(_plan.ColorKey is { IsChange: true } key ? ColorRows(key) : [])
            .Select(row => $"{row.Title}: {row.Summary}"),
    ];

    protected override ToolWriteResult Apply() => _apply(_plan);

    protected override void ReadAgain() => _source = _readAgain();

    protected override void ShowPlan(string notice)
    {
        var groupUuids = _groupUuids.Where(uuid => !_excluded.Contains(uuid)).ToList();
        _plan = BaseKeyPlanner.Plan(_source.Read, _source.MenuKeys, groupUuids, _source.AppKeys) with { ColorKey = _source.ColorKey };
        ShowConfirm(
            [.. _plan.Items.Select(CreateRow), .. _plan is { Problem: "", ColorKey: { } key } ? ColorRows(key) : []],
            _plan.Problem != "" ? _plan.Problem
            : _plan.Items.Count == 0 && !HasChanges ? Ui.Get("setup.noGroups")
            : notice != "" ? notice
            : HasChanges || IsWaitingForTable ? ""
            : Ui.Get("setup.nothingToDo"));
    }

    private PlanRow CreateRow(BaseKeyPlanItem item) =>
        PlanRow.Create(item, (_source.StepKeys ?? SubToolStepKeys.Default).Without(_source.AppKeys ?? new HashSet<int>()));

    private static IEnumerable<PlanRow> ColorRows(ColorPickKey key) => PlanRow.Create(key) is { } row ? [row] : [];
}

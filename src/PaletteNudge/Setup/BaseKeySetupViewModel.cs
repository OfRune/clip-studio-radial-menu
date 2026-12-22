using System.ComponentModel;
using PaletteNudge.Logging;
using PaletteNudge.Tools;
using PaletteNudge.Strings;

namespace PaletteNudge.Setup;

internal enum SetupStep
{
    /// <summary>슬롯에 쓸 그룹을 고른다.</summary>
    Choose,

    /// <summary>바뀔 내용을 보고 확인한다. 여기까지는 CSP 파일을 건드리지 않는다.</summary>
    Confirm,

    /// <summary>사용자가 CSP를 종료하기를 기다린다.</summary>
    WaitForExit,

    /// <summary>백업하고 고치는 중이다. 끝날 때까지 닫을 수 없다.</summary>
    Apply,

    /// <summary>결과를 보여 준다.</summary>
    Result,
}

/// <summary>기준 키 지정 화면의 단계를 진행한다(FR-031, FR-046). 한 스레드에서만 부른다.</summary>
internal sealed class BaseKeySetupViewModel : INotifyPropertyChanged
{
    private readonly Func<(ToolReadResult Read, IReadOnlySet<string> MenuKeys)> _readAgain;
    private readonly Func<bool> _isCspRunning;
    private readonly Func<BaseKeyPlan, ToolWriteResult> _apply;
    private readonly ILog _log;

    private ToolReadResult _read;
    private IReadOnlySet<string>? _menuKeys;
    private BaseKeyPlan _plan = new([], "");
    private ToolWriteResult? _result;

    /// <param name="read">지금 읽어 둔 도구 목록.</param>
    /// <param name="menuKeys">메뉴 명령과 자동 동작이 수정키 없이 쓰는 키의 이름. 읽지 못했으면 null.</param>
    /// <param name="readAgain">도구 목록과 메뉴 키를 파일에서 다시 읽는다.</param>
    /// <param name="apply">확인한 계획을 CSP 파일에 적는다.</param>
    public BaseKeySetupViewModel(
        ToolReadResult read,
        IReadOnlySet<string>? menuKeys,
        Func<(ToolReadResult Read, IReadOnlySet<string> MenuKeys)> readAgain,
        Func<bool> isCspRunning,
        Func<BaseKeyPlan, ToolWriteResult> apply,
        ILog log)
    {
        (_readAgain, _isCspRunning, _apply, _log) = (readAgain, isCspRunning, apply, log);
        (_read, _menuKeys) = (read, menuKeys);
        Tools = CreateChoices(new HashSet<string>());
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public SetupStep Step { get; private set; } = SetupStep.Choose;

    public bool IsChoosing => Step == SetupStep.Choose;

    public bool IsConfirming => Step == SetupStep.Confirm;

    public bool IsWaiting => Step == SetupStep.WaitForExit;

    public bool IsApplying => Step == SetupStep.Apply;

    public bool IsFinished => Step == SetupStep.Result;

    public IReadOnlyList<ToolChoice> Tools { get; private set; }

    public string SelectedText
    {
        get
        {
            var count = SelectedUuids().Count;
            return count < BaseKeyPlanner.MaxGroups
                ? Ui.Format("setup.chosen", count, BaseKeyPlanner.MaxGroups)
                : Ui.Format("setup.chosenFull", count, BaseKeyPlanner.MaxGroups);
        }
    }

    public bool CanGoToConfirm => IsChoosing && SelectedUuids().Count > 0;

    public IReadOnlyList<PlanRow> Rows { get; private set; } = [];

    /// <summary>확인 화면에 알릴 내용. 없으면 빈 문자열.</summary>
    public string ConfirmNotice { get; private set; } = "";

    public bool CanConfirm => IsConfirming && _plan.Problem == "" && _plan.Items.Any(item => item.IsChange);

    public bool IsApplied => _result?.Status is ToolWriteStatus.Applied;

    public string ResultText => IsApplied ? Ui.Get("setup.done") : _result?.Reason ?? "";

    /// <summary>실제로 고친 항목.</summary>
    public IReadOnlyList<string> AppliedItems { get; private set; } = [];

    /// <summary>만든 백업 폴더. 없으면 null.</summary>
    public string? BackupFolder => _result?.BackupFolder;

    public bool HasBackup => BackupFolder is not null;

    /// <summary>파일이 고치기 전과 같을 때만 다시 할 수 있다.</summary>
    public bool CanRetry => IsFinished && _result?.Status is ToolWriteStatus.Refused or ToolWriteStatus.Failed;

    public bool CanClose => !IsApplying;

    public void GoToConfirm()
    {
        if (CanGoToConfirm)
        {
            ShowPlan("");
        }
    }

    public void GoBackToChoose()
    {
        if (IsConfirming)
        {
            MoveTo(SetupStep.Choose);
        }
    }

    /// <summary>기존 키가 없어지는 그룹을 빼고 계획을 다시 세운다.</summary>
    public void Exclude(string groupUuid)
    {
        if (!IsConfirming)
        {
            return;
        }

        foreach (var group in Tools.SelectMany(tool => tool.Groups).Where(group => group.Uuid == groupUuid))
        {
            group.IsSelected = false;
        }

        ShowPlan("");
    }

    /// <summary>사용자가 바뀔 내용을 확인했다. CSP가 꺼져 있으면 바로 고친다.</summary>
    public async Task ConfirmAsync()
    {
        if (!CanConfirm)
        {
            return;
        }

        _log.Write("setup", new { step = "confirm", changes = _plan.Items.Count(item => item.IsChange) });
        MoveTo(SetupStep.WaitForExit);
        await ApplyIfCspExitedAsync();
    }

    /// <summary>CSP가 종료되었으면 고친다. 기다리는 동안 되풀이해서 부른다.</summary>
    public async Task ApplyIfCspExitedAsync()
    {
        if (!IsWaiting || _isCspRunning())
        {
            return;
        }

        MoveTo(SetupStep.Apply);
        var plan = _plan;
        ToolWriteResult result;
        try
        {
            result = await Task.Run(() => _apply(plan));
        }
        catch (Exception e)
        {
            // 고치기 시작한 뒤의 오류는 ToolWriter가 처리하므로, 여기서 잡는 것은 시작하기 전의 오류다
            _log.WriteError("BaseKeySetup.Apply", e);
            result = new ToolWriteResult(ToolWriteStatus.Failed, Ui.Get("setup.unexpected"));
        }

        if (result.Status == ToolWriteStatus.PlanChanged)
        {
            await PlanAgainAsync(result.Reason);
        }
        else if (result.Status == ToolWriteStatus.Refused && _isCspRunning())
        {
            // 그사이 CSP를 다시 켰다. 아직 아무것도 하지 않았으므로 계속 기다린다
            MoveTo(SetupStep.WaitForExit);
        }
        else
        {
            AppliedItems = result.Status == ToolWriteStatus.Applied
                ? plan.Items.Where(item => item.IsChange).Select(PlanRow.Create).Select(row => $"{row.Title}: {row.Summary}").ToList()
                : [];
            ShowResult(result);
        }
    }

    /// <summary>파일을 다시 읽어 확인 화면부터 다시 한다.</summary>
    public async Task RetryAsync()
    {
        if (CanRetry)
        {
            MoveTo(SetupStep.Apply);
            await PlanAgainAsync("");
        }
    }

    private async Task PlanAgainAsync(string notice)
    {
        try
        {
            (_read, _menuKeys) = await Task.Run(_readAgain);
        }
        catch (Exception e)
        {
            _log.WriteError("BaseKeySetup.ReadAgain", e);
            ShowResult(new ToolWriteResult(
                ToolWriteStatus.Refused, Ui.Get("setup.readFailed")));
            return;
        }

        Tools = CreateChoices(SelectedUuids().ToHashSet());
        ShowPlan(notice);
    }

    private void ShowPlan(string notice)
    {
        _plan = BaseKeyPlanner.Plan(_read, _menuKeys, SelectedUuids());
        Rows = _plan.Items.Select(PlanRow.Create).ToList();
        ConfirmNotice = _plan.Problem != "" ? _plan.Problem
            : _plan.Items.Count == 0 ? Ui.Get("setup.noGroups")
            : notice != "" ? notice
            : _plan.Items.Any(item => item.IsChange) ? ""
            : Ui.Get("setup.nothingToDo");
        MoveTo(SetupStep.Confirm);
    }

    private void ShowResult(ToolWriteResult result)
    {
        _result = result;
        MoveTo(SetupStep.Result);
    }

    private List<string> SelectedUuids() =>
        Tools.SelectMany(tool => tool.Groups).Where(group => group.IsSelected).Select(group => group.Uuid).ToList();

    private List<ToolChoice> CreateChoices(IReadOnlySet<string> selected)
    {
        var builder = new KeySequenceBuilder(_read, _menuKeys);
        var tools = _read.Tools
            .Where(tool => tool.Groups.Count > 0)
            .Select(tool => new ToolChoice(tool.Name, tool.Groups.Select(group =>
            {
                var (start, problem) = builder.FindBase(group);
                var detail = start is null ? problem : Ui.Format("setup.baseKey", start.Key.Name);
                return new GroupChoice(group.Uuid, group.Name, detail, selected.Contains(group.Uuid));
            }).ToList()))
            .ToList();
        var groups = tools.SelectMany(tool => tool.Groups).ToList();
        void UpdateLimit()
        {
            var isReached = groups.Count(group => group.IsSelected) >= BaseKeyPlanner.MaxGroups;
            groups.ForEach(group => group.SetLimitReached(isReached));
        }

        UpdateLimit();
        foreach (var group in groups)
        {
            group.SelectionChanged += (_, _) =>
            {
                UpdateLimit();
                NotifyAll();
            };
        }

        return tools;
    }

    private void MoveTo(SetupStep step)
    {
        Step = step;
        NotifyAll();
    }

    // 이름이 비어 있으면 모든 속성이 바뀐 것으로 본다
    private void NotifyAll() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
}

using System.ComponentModel;
using PaletteNudge.Logging;
using PaletteNudge.Strings;
using PaletteNudge.Tools;

namespace PaletteNudge.Setup;

internal enum SetupStep
{
    /// <summary>바뀔 내용을 보고 확인한다. 여기까지는 CSP 파일을 건드리지 않는다.</summary>
    Confirm,

    /// <summary>사용자가 CSP를 종료하기를 기다린다.</summary>
    WaitForExit,

    /// <summary>백업하고 고치는 중이다. 끝날 때까지 닫을 수 없다.</summary>
    Apply,

    /// <summary>결과를 보여 준다.</summary>
    Result,
}

/// <summary>
/// CSP의 단축키를 고치는 화면의 단계를 진행한다: 확인, CSP 종료 기다리기, 고치기, 결과.
/// 첫 설정 도움(FR-031)과 처음 상태로 복원(FR-015)이 같은 순서를 쓴다. 한 스레드에서만 부른다.
/// </summary>
internal abstract class KeyEditViewModel(Func<bool> isCspRunning, ILog log) : INotifyPropertyChanged
{
    private ToolWriteResult? _result;

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>창 제목.</summary>
    public abstract string Title { get; }

    /// <summary>확인 화면 맨 위의 큰 글자. 무엇을 하는지 한 문장으로 알린다.</summary>
    public abstract string HeadlineText { get; }

    /// <summary>큰 글자 아래의 설명.</summary>
    public abstract string IntroText { get; }

    /// <summary>확인 버튼의 글자.</summary>
    public abstract string ApplyText { get; }

    public SetupStep Step { get; private set; } = SetupStep.Confirm;

    public bool IsConfirming => Step == SetupStep.Confirm;

    public bool IsWaiting => Step == SetupStep.WaitForExit;

    public bool IsApplying => Step == SetupStep.Apply;

    public bool IsFinished => Step == SetupStep.Result;

    public IReadOnlyList<PlanRow> Rows { get; private set; } = [];

    /// <summary>확인 화면에 알릴 내용. 없으면 빈 문자열.</summary>
    public string ConfirmNotice { get; private set; } = "";

    public bool CanConfirm => IsConfirming && HasChanges;

    public bool IsApplied => _result?.Status is ToolWriteStatus.Applied;

    public string ResultText => IsApplied ? DoneText : _result?.Reason ?? "";

    /// <summary>고쳤지만 함께 지정하지 못한 것이 있으면 그 이유. 없으면 빈 문자열.</summary>
    public string ResultNotice => IsApplied ? SkippedText : "";

    /// <summary>고친 뒤 이어서 할 일을 알리는 문구. 없으면 빈 문자열.</summary>
    public string NextText => IsApplied ? GuideText : "";

    /// <summary>실제로 고친 항목.</summary>
    public IReadOnlyList<string> AppliedItems { get; private set; } = [];

    /// <summary>만든 백업 폴더. 없으면 null.</summary>
    public string? BackupFolder => _result?.BackupFolder;

    public bool HasBackup => BackupFolder is not null;

    /// <summary>파일이 고치기 전과 같을 때만 다시 할 수 있다.</summary>
    public bool CanRetry => IsFinished && _result?.Status is ToolWriteStatus.Refused or ToolWriteStatus.Failed;

    public bool CanClose => !IsApplying;

    /// <summary>고친 뒤 이어서 할 일. 없으면 빈 문자열.</summary>
    protected virtual string GuideText => "";

    /// <summary>고친 뒤 결과 화면에 보일 문구.</summary>
    protected abstract string DoneText { get; }

    /// <summary>계획에서 지정하지 못하는 것과 그 이유. 없으면 빈 문자열.</summary>
    protected virtual string SkippedText => "";

    /// <summary>계획에 문제가 없고 바꿀 단축키가 있는지.</summary>
    protected abstract bool HasChanges { get; }

    /// <summary>계획대로 바뀔 항목의 설명.</summary>
    protected abstract IReadOnlyList<string> DescribeChanges();

    /// <summary>지금 계획을 CSP 파일에 적는다. 다른 스레드에서 부른다.</summary>
    protected abstract ToolWriteResult Apply();

    /// <summary>CSP 파일을 다시 읽는다. 다른 스레드에서 부른다.</summary>
    protected abstract void ReadAgain();

    /// <summary>읽어 둔 내용으로 계획을 세워 <see cref="ShowConfirm"/>으로 보인다.</summary>
    /// <param name="notice">계획을 다시 세운 이유. 없으면 빈 문자열.</param>
    protected abstract void ShowPlan(string notice);

    /// <summary>확인 화면에서 CSP 파일이 바뀌기를 기다리는 중이면 다시 확인한다. 창이 열려 있는 동안 되풀이해서 부른다.</summary>
    public virtual Task RefreshAsync() => Task.CompletedTask;

    /// <summary>사용자가 바뀔 내용을 확인했다. CSP가 꺼져 있으면 바로 고친다.</summary>
    public async Task ConfirmAsync()
    {
        if (!CanConfirm)
        {
            return;
        }

        log.Write("setup", new { step = "confirm", changes = DescribeChanges().Count });
        MoveTo(SetupStep.WaitForExit);
        await ApplyIfCspExitedAsync();
    }

    /// <summary>CSP가 종료되었으면 고친다. 기다리는 동안 되풀이해서 부른다.</summary>
    public async Task ApplyIfCspExitedAsync()
    {
        if (!IsWaiting || isCspRunning())
        {
            return;
        }

        MoveTo(SetupStep.Apply);
        ToolWriteResult result;
        try
        {
            result = await Task.Run(Apply);
        }
        catch (Exception e)
        {
            // 고치기 시작한 뒤의 오류는 ToolWriter가 처리하므로, 여기서 잡는 것은 시작하기 전의 오류다
            log.WriteError($"{GetType().Name}.Apply", e);
            result = new ToolWriteResult(ToolWriteStatus.Failed, Ui.Get("setup.unexpected"));
        }

        if (result.Status == ToolWriteStatus.PlanChanged)
        {
            await PlanAgainAsync(result.Reason);
        }
        else if (result.Status == ToolWriteStatus.Refused && isCspRunning())
        {
            // 그사이 CSP를 다시 켰다. 아직 아무것도 하지 않았으므로 계속 기다린다
            MoveTo(SetupStep.WaitForExit);
        }
        else
        {
            AppliedItems = result.Status == ToolWriteStatus.Applied ? DescribeChanges() : [];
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

    protected void ShowConfirm(IReadOnlyList<PlanRow> rows, string notice)
    {
        (Rows, ConfirmNotice) = (rows, notice);
        MoveTo(SetupStep.Confirm);
    }

    private async Task PlanAgainAsync(string notice)
    {
        try
        {
            await Task.Run(ReadAgain);
        }
        catch (Exception e)
        {
            log.WriteError($"{GetType().Name}.ReadAgain", e);
            ShowResult(new ToolWriteResult(ToolWriteStatus.Refused, Ui.Get("setup.readFailed")));
            return;
        }

        ShowPlan(notice);
    }

    private void ShowResult(ToolWriteResult result)
    {
        _result = result;
        MoveTo(SetupStep.Result);
    }

    private void MoveTo(SetupStep step)
    {
        Step = step;
        // 이름이 비어 있으면 모든 속성이 바뀐 것으로 본다
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
    }
}

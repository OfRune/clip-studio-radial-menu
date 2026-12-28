using System.ComponentModel;
using System.Windows.Input;
using PaletteNudge.Settings;
using PaletteNudge.Strings;

namespace PaletteNudge.Slots;

/// <summary>사용자가 직접 누르는 키 하나의 입력(FR-041). 바로 실행 키와 세트 키가 같은 규칙을 쓴다(slot-config FR-001, ui-ux FR-036).</summary>
/// <param name="virtualKey">저장된 키. 없으면 null.</param>
internal abstract class KeyInput(int? virtualKey) : INotifyPropertyChanged
{
    private bool _isCapturing;
    private string _problem = "";
    private bool _isKeyTaken;
    private string _cspConflict = "";
    private string _cspNotice = "";

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>지정한 키가 바뀌었다.</summary>
    public event EventHandler? KeyChanged;

    public abstract string Title { get; }

    /// <summary>화면 읽기 프로그램이 읽을 입력칸 이름과 지금 키.</summary>
    public abstract string KeyInputName { get; }

    public abstract string ClearName { get; }

    public int? VirtualKey { get; private set; } = virtualKey;

    public string KeyText => _isCapturing ? Ui.Get("slot.pressKey") : KeyName;

    /// <summary>지정하지 못했거나 지정한 키를 받지 못하는 이유.</summary>
    public string ProblemText =>
        _problem != "" ? _problem
        : _isKeyTaken ? Ui.Get("slotKey.problem.taken")
        : "";

    public bool HasProblem => ProblemText != "";

    /// <summary>지정한 키에 대한 안내. CSP 단축키와 겹쳐도 막지 않고 여기에서 알린다(FR-002). 이유를 보이는 동안에는 숨긴다.</summary>
    public string NoticeText => ProblemText == "" && VirtualKey is { } key
        ? string.Join(". ", new[] { SlotKeyRules.Describe(key), _cspConflict, _cspNotice }.Where(text => text != ""))
        : "";

    public bool CanClear => VirtualKey is not null;

    public bool IsCapturing => _isCapturing;

    /// <summary>다른 프로그램이 먼저 등록해서 앱이 이 키를 받지 못하는지. 키를 바꾸면 지워진다.</summary>
    public bool IsKeyTaken
    {
        get => _isKeyTaken;
        set
        {
            if (value != _isKeyTaken)
            {
                _isKeyTaken = value;
                Update(_isCapturing, _problem);
            }
        }
    }

    protected string KeyName => VirtualKey is { } key ? SlotKeyRules.NameOf(key) : Ui.Get("slot.noKey");

    /// <summary>다음에 누르는 키를 받기 시작한다.</summary>
    public void StartCapture() => Update(isCapturing: true, problem: "");

    /// <summary>지정하지 않고 원래 키로 돌아간다.</summary>
    public void CancelCapture()
    {
        if (_isCapturing)
        {
            Update(isCapturing: false, problem: "");
        }
    }

    /// <summary>입력칸에서 누른 키를 처리한다. 창이 이 키를 평소처럼 쓰면 안 되면 true.</summary>
    public bool HandleKey(Key key, bool hasModifier, bool isRepeat)
    {
        // Tab은 입력 중에도 다음 칸으로 옮기는 데 쓴다(FR-047). 칸을 벗어나면 입력이 취소된다
        if (!_isCapturing || key == Key.Tab)
        {
            return false;
        }

        if (isRepeat)
        {
            // 입력을 시작하려고 누른 Enter가 이어지는 것이다
            return true;
        }

        if (key == Key.Escape)
        {
            CancelCapture();
        }
        else
        {
            Press(KeyInterop.VirtualKeyFromKey(key), hasModifier);
        }

        return true;
    }

    /// <summary>누른 키를 지정한다. 쓸 수 없는 키면 이유를 보이고 다른 키를 계속 기다린다.</summary>
    public void Press(int virtualKey, bool hasModifier)
    {
        if (!_isCapturing)
        {
            return;
        }

        if (FindProblem(virtualKey) is { } problem)
        {
            Update(isCapturing: true, problem);
        }
        else if (hasModifier)
        {
            Update(isCapturing: true, Ui.Get("slotKey.problem.withModifier"));
        }
        else
        {
            Set(virtualKey);
        }
    }

    public void Clear() => Set(null);

    /// <summary>설정 파일에 저장할 값. 지정하지 않았으면 null.</summary>
    public SlotKeySettings? ToSettings() => VirtualKey is { } key ? new SlotKeySettings { Vk = key, Name = SlotKeyRules.NameOf(key) } : null;

    /// <summary>지정한 키가 CSP 단축키와 겹치는지 확인한 결과를 바꾼다.</summary>
    public void SetCspCheck(string conflict, string notice)
    {
        (_cspConflict, _cspNotice) = (conflict, notice);
        NotifyAll();
    }

    private void Set(int? virtualKey)
    {
        var isChanged = virtualKey != VirtualKey;
        VirtualKey = virtualKey;
        _isKeyTaken &= !isChanged;
        Update(isCapturing: false, problem: "");
        if (isChanged)
        {
            KeyChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private void Update(bool isCapturing, string problem)
    {
        _isCapturing = isCapturing;
        _problem = problem;
        NotifyAll();
    }

    /// <summary>이 칸에 쓸 수 없는 키면 이유, 쓸 수 있으면 null.</summary>
    protected abstract string? FindProblem(int virtualKey);

    // 이름이 비어 있으면 모든 속성이 바뀐 것으로 본다
    protected void NotifyAll() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
}

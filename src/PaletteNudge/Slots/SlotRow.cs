using System.ComponentModel;
using System.Windows.Input;
using PaletteNudge.Relay;

namespace PaletteNudge.Slots;

/// <summary>슬롯 한 줄의 상태와 슬롯 키 입력(FR-001, FR-041), 연결(FR-003).</summary>
/// <param name="number">슬롯 번호(1~5).</param>
/// <param name="virtualKey">저장된 슬롯 키. 없으면 null.</param>
/// <param name="link">저장된 연결. 없으면 null.</param>
/// <param name="findProblem">이 슬롯에 쓸 수 없는 키면 이유를, 쓸 수 있으면 null을 돌려준다.</param>
internal sealed class SlotRow(int number, int? virtualKey, SlotLink? link, Func<SlotRow, int, string?> findProblem)
    : INotifyPropertyChanged
{
    private bool _isCapturing;
    private string _problem = "";
    private bool _isKeyTaken;
    private string _cspConflict = "";
    private string _cspNotice = "";

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>슬롯 키가 바뀌었다.</summary>
    public event EventHandler? KeyChanged;

    /// <summary>사용자가 표시 이름을 바꿨다.</summary>
    public event EventHandler? LabelChanged;

    public int Number => number;

    public string Title => $"슬롯 {number}";

    public string KeyInputName => $"슬롯 {number} 키, 지금 {KeyName}";

    public string ClearName => $"슬롯 {number} 키 지우기";

    public int? VirtualKey { get; private set; } = virtualKey;

    public string KeyText => _isCapturing ? "키를 누르세요" : KeyName;

    /// <summary>지정하지 못했거나 지정한 키를 받지 못하는 이유.</summary>
    public string ProblemText =>
        _problem != "" ? _problem
        : _isKeyTaken ? "다른 프로그램이 이 키를 쓰고 있습니다"
        : _cspConflict != "" ? $"{_cspConflict}. CSP에서 이 키를 쓰려면 슬롯 키를 바꿔 주세요"
        : "";

    public bool HasProblem => ProblemText != "";

    /// <summary>지정한 키에 대한 안내. 이유를 보이는 동안에는 숨긴다.</summary>
    public string NoticeText => ProblemText == "" && VirtualKey is { } key
        ? string.Join(". ", new[] { SlotKeyRules.Describe(key), _cspNotice }.Where(text => text != ""))
        : "";

    public bool CanClear => VirtualKey is not null;

    public SlotLink? Link { get; private set; } = link;

    /// <summary>연결의 표시 이름. 연결이 없으면 빈 문자열이고 바꿀 수 없다.</summary>
    public string Label
    {
        get => Link?.Label ?? "";
        set
        {
            var changed = Link?.WithLabel(value);
            var isChanged = changed != Link;
            Link = changed;
            // 비우거나 앞뒤에 공백을 넣은 값은 고쳐서 다시 보인다
            NotifyAll();
            if (isChanged)
            {
                LabelChanged?.Invoke(this, EventArgs.Empty);
            }
        }
    }

    public string LabelInputName => $"슬롯 {number} 표시 이름";

    /// <summary>슬롯 키를 누르면 보낼 키 순서. 연결이 없거나 쓸 수 없으면 null.</summary>
    public KeySequence? Keys { get; private set; }

    /// <summary>연결이 있는데 쓸 수 없는 이유.</summary>
    public string LinkProblemText { get; private set; } = "";

    /// <summary>실제로 연결된 CSP의 서브툴과 보낼 키, 또는 키 조합. 사용자가 정한 표시 이름은 옆의 입력칸(<see cref="Label"/>)에 보인다.</summary>
    public string LinkText =>
        Link is null ? "연결 없음"
        : Link.Combination is not null ? $"키 {Link.Name}"
        : Keys is null ? Link.Name
        : $"{Link.Name}  ({Keys.KeysText})";

    public string LinkButtonName => $"슬롯 {number}에 연결";

    public string UnlinkButtonName => $"슬롯 {number} 연결 지우기";

    public bool CanUnlink => Link is not null;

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

    private string KeyName => VirtualKey is { } key ? SlotKeyRules.NameOf(key) : "없음";

    /// <summary>다음에 누르는 키를 슬롯 키로 받기 시작한다.</summary>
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

    /// <summary>누른 키를 슬롯 키로 지정한다. 쓸 수 없는 키면 이유를 보이고 다른 키를 계속 기다린다.</summary>
    public void Press(int virtualKey, bool hasModifier)
    {
        if (!_isCapturing)
        {
            return;
        }

        if (findProblem(this, virtualKey) is { } problem)
        {
            Update(isCapturing: true, problem);
        }
        else if (hasModifier)
        {
            Update(isCapturing: true, "Ctrl, Alt, Shift, Win 없이 키 하나만 눌러 주세요");
        }
        else
        {
            Set(virtualKey);
        }
    }

    public void Clear() => Set(null);

    /// <summary>연결과, 그 연결로 보낼 키 순서 또는 쓸 수 없는 이유를 함께 바꾼다.</summary>
    public void SetLink(SlotLink? link, KeySequence? keys, string problem)
    {
        (Link, Keys, LinkProblemText) = (link, keys, problem);
        NotifyAll();
    }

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

    // 이름이 비어 있으면 모든 속성이 바뀐 것으로 본다
    private void NotifyAll() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
}

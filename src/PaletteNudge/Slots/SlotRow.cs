using System.ComponentModel;
using System.Windows.Input;
using PaletteNudge.Relay;
using PaletteNudge.Strings;

namespace PaletteNudge.Slots;

/// <summary>슬롯 한 줄의 상태와 슬롯 키 입력(FR-001, FR-041), 연결(FR-003).</summary>
/// <param name="number">슬롯 번호(1~8).</param>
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

    public string Title => Ui.Format("slot.title", number);

    public string KeyInputName => Ui.Format("slot.keyInputName", number, KeyName);

    public string ClearName => Ui.Format("slot.clearName", number);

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

    public string LabelInputName => Ui.Format("slot.labelInputName", number);

    /// <summary>슬롯 키를 누르면 보낼 키 순서. 연결이 없거나 쓸 수 없으면 null.</summary>
    public KeySequence? Keys { get; private set; }

    /// <summary>연결이 있는데 쓸 수 없는 이유.</summary>
    public string LinkProblemText { get; private set; } = "";

    /// <summary>다음에 할 일을 알리는 안내. 슬롯이 모두 비어 있으면 첫 줄에만 보인다(FR-044).</summary>
    public string HintText { get; private set; } = "";

    /// <summary>연결은 쓸 수 있지만 알아 둘 내용. 예: 다른 그룹과 같은 키라서 번갈아 선택된다.</summary>
    public string LinkNoticeText { get; private set; } = "";

    /// <summary>실제로 연결된 CSP의 서브툴과 보낼 키, 또는 키 조합. 사용자가 정한 표시 이름은 옆의 입력칸(<see cref="Label"/>)에 보인다.</summary>
    public string LinkText =>
        Link is null ? Ui.Get("slot.noLink")
        : Link.Combination is not null ? Ui.Format("slot.linkedKeys", Link.Name)
        : Link.FeatureId is not null ? Keys is null ? Link.Name : $"{Link.Name}  ({Keys.StepsText})"
        : (Link.Switch?.DisplayName(Link.Name) ?? Link.Name) is var name && Keys is null ? name
        : $"{name}  ({Keys.KeysText})";

    public string FeatureButtonName => Ui.Format("slot.featureName", number);

    /// <summary>기능 고르기 목록 창의 제목.</summary>
    public string FeatureTitle => Ui.Format("features.title", number);

    public string PickButtonName => Ui.Format("slot.pickName", number);

    /// <summary>서브툴 고르기 목록 창의 제목.</summary>
    public string PickTitle => Ui.Format("picker.title", number);

    /// <summary>시험 전송의 진행이나 결과. 시험하지 않았으면 빈 문자열.</summary>
    public string TestText { get; private set; } = "";

    /// <summary>이 슬롯을 시험하는 중인지. 시험 전송 버튼이 취소 버튼이 된다.</summary>
    public bool IsTesting { get; private set; }

    /// <summary>다른 슬롯을 시험하는 중이면 시험 전송 버튼을 누를 수 없다.</summary>
    public bool CanTest { get; private set; } = true;

    public string TestButtonText => IsTesting ? Ui.Get("slot.testCancel") : Ui.Get("slot.test");

    public string TestButtonName => IsTesting ? Ui.Format("slot.testCancelName", number) : Ui.Format("slot.testName", number);

    public string UnlinkButtonName => Ui.Format("slot.unlinkName", number);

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

    private string KeyName => VirtualKey is { } key ? SlotKeyRules.NameOf(key) : Ui.Get("slot.noKey");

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
            Update(isCapturing: true, Ui.Get("slotKey.problem.withModifier"));
        }
        else
        {
            Set(virtualKey);
        }
    }

    public void Clear() => Set(null);

    /// <summary>연결과, 그 연결로 보낼 키 순서 또는 쓸 수 없는 이유를 함께 바꾼다.</summary>
    /// <param name="notice">쓸 수 있는 연결에 함께 보일 안내.</param>
    public void SetLink(SlotLink? link, KeySequence? keys, string problem, string notice = "")
    {
        (Link, Keys, LinkProblemText, LinkNoticeText) = (link, keys, problem, notice);
        NotifyAll();
    }

    public void SetHint(string text)
    {
        HintText = text;
        NotifyAll();
    }

    public void SetTestText(string text)
    {
        TestText = text;
        NotifyAll();
    }

    /// <param name="testing">시험 중인 슬롯. 없으면 null.</param>
    public void SetTesting(SlotRow? testing)
    {
        (IsTesting, CanTest) = (testing == this, testing is null || testing == this);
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

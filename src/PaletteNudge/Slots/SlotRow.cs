using System.ComponentModel;

namespace PaletteNudge.Slots;

/// <summary>슬롯 한 줄의 상태와 슬롯 키 입력(FR-001, FR-041).</summary>
/// <param name="number">슬롯 번호(1~5).</param>
/// <param name="virtualKey">저장된 슬롯 키. 없으면 null.</param>
/// <param name="findProblem">이 슬롯에 쓸 수 없는 키면 이유를, 쓸 수 있으면 null을 돌려준다.</param>
internal sealed class SlotRow(int number, int? virtualKey, Func<SlotRow, int, string?> findProblem) : INotifyPropertyChanged
{
    private bool _isCapturing;
    private string _problem = "";

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>슬롯 키가 바뀌었다.</summary>
    public event EventHandler? KeyChanged;

    public int Number => number;

    public string Title => $"슬롯 {number}";

    public string KeyInputName => $"슬롯 {number} 키, 지금 {KeyName}";

    public string ClearName => $"슬롯 {number} 키 지우기";

    public int? VirtualKey { get; private set; } = virtualKey;

    public string KeyText => _isCapturing ? "키를 누르세요" : KeyName;

    /// <summary>지정하지 못한 이유.</summary>
    public string ProblemText => _problem;

    /// <summary>지정한 키에 대한 안내. 이유를 보이는 동안에는 숨긴다.</summary>
    public string NoticeText => _problem == "" && VirtualKey is { } key ? SlotKeyRules.Describe(key) : "";

    public bool CanClear => VirtualKey is not null;

    public bool IsCapturing => _isCapturing;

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

    private void Set(int? virtualKey)
    {
        var isChanged = virtualKey != VirtualKey;
        VirtualKey = virtualKey;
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
        // 이름이 비어 있으면 모든 속성이 바뀐 것으로 본다
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
    }
}

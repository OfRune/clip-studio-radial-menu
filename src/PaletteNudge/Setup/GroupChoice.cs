using System.ComponentModel;

namespace PaletteNudge.Setup;

/// <summary>기준 키 지정에서 고를 수 있는 그룹을 도구별로 묶은 것.</summary>
internal sealed record ToolChoice(string Name, IReadOnlyList<GroupChoice> Groups);

/// <summary>사용자가 고르는 그룹 하나.</summary>
internal sealed class GroupChoice(string uuid, string name, string detail, bool isSelected) : INotifyPropertyChanged
{
    private bool _isSelected = isSelected;
    private bool _isLimitReached;

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>사용자가 고르거나 고르기를 취소했다.</summary>
    public event EventHandler? SelectionChanged;

    public string Uuid => uuid;

    /// <summary>그룹 이름과 지금의 기준 키.</summary>
    public string Text => $"{name} ({detail})";

    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (value != _isSelected)
            {
                _isSelected = value;
                SelectionChanged?.Invoke(this, EventArgs.Empty);
                NotifyAll();
            }
        }
    }

    /// <summary>고를 수 있는 수를 다 채우면 고른 그룹만 바꿀 수 있다.</summary>
    public bool CanChange => _isSelected || !_isLimitReached;

    public void SetLimitReached(bool isReached)
    {
        _isLimitReached = isReached;
        NotifyAll();
    }

    // 이름이 비어 있으면 모든 속성이 바뀐 것으로 본다
    private void NotifyAll() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
}

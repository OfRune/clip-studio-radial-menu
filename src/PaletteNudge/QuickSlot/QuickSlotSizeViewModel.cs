using System.ComponentModel;
using PaletteNudge.Strings;

namespace PaletteNudge.QuickSlot;

/// <summary>설정 창에서 원형 퀵슬롯의 크기를 고르는 곳(ui-ux FR-057). 바꾸면 바로 알려 반영하고 저장하게 한다.</summary>
internal sealed class QuickSlotSizeViewModel(int percent) : INotifyPropertyChanged
{
    private int _percent = QuickSlotScale.Normalize(percent);

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>사용자가 크기를 바꿨다. 값은 퍼센트다.</summary>
    public event Action<int>? Changed;

    public int Percent
    {
        get => _percent;
        set
        {
            var percent = QuickSlotScale.Normalize(value);
            if (percent == _percent)
            {
                return;
            }

            _percent = percent;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
            Changed?.Invoke(percent);
        }
    }

    public string PercentText => Ui.Format("quickSlot.sizeValue", _percent);

    public bool CanReset => _percent != QuickSlotScale.Default;

    public void Reset() => Percent = QuickSlotScale.Default;
}

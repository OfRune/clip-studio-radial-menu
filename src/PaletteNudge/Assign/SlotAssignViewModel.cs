using System.ComponentModel;
using PaletteNudge.Presets;
using PaletteNudge.Slots;
using PaletteNudge.Strings;

namespace PaletteNudge.Assign;

/// <summary>
/// 슬롯 할당 화면(ui-ux FR-042). 칸을 고르고 항목을 넣으면 그 칸에 연결하고 다음 칸을 고른다.
/// </summary>
internal sealed class SlotAssignViewModel(SlotListViewModel slots, ItemListViewModel items, PresetListViewModel presets) : INotifyPropertyChanged
{
    private SlotRow _selectedSlot = slots.Slots[0];

    public event PropertyChangedEventHandler? PropertyChanged;

    public SlotListViewModel Slots => slots;

    public ItemListViewModel Items => items;

    public PresetListViewModel Presets => presets;

    /// <summary>항목을 연결할 칸. 세부 영역도 이 칸을 보인다.</summary>
    public SlotRow SelectedSlot
    {
        get => _selectedSlot;
        set
        {
            if (value is not null && value != _selectedSlot)
            {
                _selectedSlot = value;
                Show("", "");
            }
        }
    }

    /// <summary>방금 연결한 결과.</summary>
    public string MessageText { get; private set; } = "";

    /// <summary>방금 누른 항목을 연결할 수 없는 이유.</summary>
    public string ProblemText { get; private set; } = "";

    /// <summary>항목을 고른 칸에 연결하고 다음 칸을 고른다. 연결할 수 없으면 이유를 보이고 칸은 그대로 둔다. 기능 묶음 줄은 연결할 것이 없어 아무 일도 하지 않는다.</summary>
    public void Assign(ItemRow row)
    {
        var slot = _selectedSlot;
        string problem;
        if (row.Tool is { } tool)
        {
            problem = slots.Link(slot, tool);
        }
        else if (row.Feature is { } feature)
        {
            problem = slots.Link(slot, feature);
        }
        else
        {
            return;
        }

        if (problem == "" && slot.Number < SlotListViewModel.SlotCount)
        {
            _selectedSlot = slots.Slots[slot.Number];
        }

        Show(problem == "" ? Ui.Format("assign.linked", slot.Number, slot.ListName) : "", problem);
    }

    private void Show(string message, string problem)
    {
        (MessageText, ProblemText) = (message, problem);
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
    }
}

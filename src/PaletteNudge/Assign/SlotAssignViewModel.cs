using System.ComponentModel;
using PaletteNudge.Presets;
using PaletteNudge.Slots;
using PaletteNudge.Strings;

namespace PaletteNudge.Assign;

/// <summary>
/// 슬롯 할당 화면(ui-ux FR-042). 칸을 고르고 항목을 넣으면 그 칸에 연결하고 다음 칸을 고른다.
/// </summary>
internal sealed class SlotAssignViewModel : INotifyPropertyChanged
{
    private SlotRow _selectedSlot;

    public SlotAssignViewModel(SlotListViewModel slots, ItemListViewModel items, PresetListViewModel presets)
    {
        (Slots, Items, Presets) = (slots, items, presets);
        _selectedSlot = slots.Slots[0];
        // 되돌리거나 세트를 바꾸면 앞서 보인 결과가 맞지 않게 된다. 이 화면의 결과는 바꾼 뒤에 다시 보인다
        slots.Changed += (_, _) => Show("", "");
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public SlotListViewModel Slots { get; }

    public ItemListViewModel Items { get; }

    public PresetListViewModel Presets { get; }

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

    /// <summary>항목을 고른 칸에 연결하고 다음 칸을 고른다. 연결할 수 없으면 이유를 보이고 칸은 그대로 둔다.</summary>
    public void Assign(ItemRow row)
    {
        var slot = _selectedSlot;
        Assign(row, slot, next: Slots.Slots[Math.Min(slot.Number, SlotListViewModel.SlotCount - 1)]);
    }

    /// <summary>고른 칸의 표시 이름을 저장하고 저장했다고 알린다. 비우면 원래 이름으로 돌아간다.</summary>
    public void SaveLabel(string label)
    {
        if (_selectedSlot.Link is null)
        {
            return;
        }

        _selectedSlot.Label = label;
        Show(Ui.Format("assign.labelSaved", _selectedSlot.Number, _selectedSlot.Label), "");
    }

    /// <summary>끌어 온 항목을 놓은 칸에 연결하고 그 칸을 고른다.</summary>
    public void Drop(ItemRow row, SlotRow slot) => Assign(row, slot, next: slot);

    /// <summary>끌어 온 칸과 놓은 칸의 연결을 맞바꾸고 놓은 칸을 고른다.</summary>
    public void Drop(SlotRow dragged, SlotRow slot)
    {
        if (dragged == slot)
        {
            return;
        }

        var isEmpty = dragged.Link is null && slot.Link is null;
        Slots.Swap(dragged, slot);
        _selectedSlot = slot;
        Show(isEmpty ? "" : Ui.Format("assign.swapped", dragged.Number, slot.Number), "");
    }

    /// <summary>그룹의 서브툴을 빈 칸에 차례로 넣고 넣은 개수를 알린다. 고른 칸은 그대로 둔다.</summary>
    public void Fill(ItemRow row)
    {
        var subTools = Items.SubToolsOf(row);
        var (count, problem) = Slots.LinkAll(subTools);
        Show(
            problem != "" ? ""
            : count < subTools.Count ? Ui.Format("assign.filledPart", subTools.Count, count)
            : Ui.Format("assign.filled", count),
            problem);
    }

    /// <param name="next">연결한 뒤에 고를 칸.</param>
    private void Assign(ItemRow row, SlotRow slot, SlotRow next)
    {
        string problem;
        if (row.Tool is { } tool)
        {
            problem = Slots.Link(slot, tool);
        }
        else if (row.Feature is { } feature)
        {
            problem = Slots.Link(slot, feature);
        }
        else
        {
            // "새로 추가됨"이나 기능 묶음 줄은 연결할 것이 없다
            return;
        }

        if (problem == "")
        {
            _selectedSlot = next;
        }

        Show(problem == "" ? Ui.Format("assign.linked", slot.Number, slot.ListName) : "", problem);
    }

    private void Show(string message, string problem)
    {
        (MessageText, ProblemText) = (message, problem);
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
    }
}

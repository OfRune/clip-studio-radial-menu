using System.ComponentModel;
using System.Windows;
using System.Windows.Media;
using PaletteNudge.Relay;
using PaletteNudge.Slots;
using PaletteNudge.Strings;

namespace PaletteNudge.QuickSlot;

/// <summary>원을 연 순간의 슬롯 연결. 원이 닫힐 때까지 이 값을 보이고 실행한다(ui-ux FR-040).</summary>
/// <param name="Keys">보낼 키 순서. 연결이 없거나 쓸 수 없으면 null.</param>
/// <param name="Problem">연결이 있는데 보낼 수 없는 이유. 로그에 남긴다.</param>
internal sealed record QuickSlotTarget(int Number, string Label, KeySequence? Keys, string Problem)
{
    /// <summary>연결이 없는 조각인지. 연결이 있는데 보낼 수 없는 조각은 아니다.</summary>
    public bool IsEmpty => Keys is null && Problem == "";

    public static QuickSlotTarget Of(SlotRow slot) =>
        new(slot.Number, slot.Label, slot.Keys, slot.LinkProblemText);
}

/// <summary>원의 조각 하나. 조각 번호가 슬롯 번호다(ui-ux FR-037).</summary>
internal sealed class QuickSlotPiece(int number) : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    public int Number => number;

    public Geometry Shape { get; } = QuickSlotLayout.ShapeOf(number);

    public Point LabelPosition { get; } = QuickSlotLayout.LabelPositionOf(number);

    public string Label { get; private set; } = Ui.Get("quickSlot.empty");

    /// <summary>골랐을 때 보낼 수 있는지. 아니면 오버레이처럼 빈 조각으로 보인다.</summary>
    public bool IsReady { get; private set; }

    /// <summary>커서가 이 조각 쪽에 있는지.</summary>
    public bool IsHighlighted { get; private set; }

    internal void Show(QuickSlotTarget target)
    {
        (Label, IsReady, IsHighlighted) = (target.Label == "" ? Ui.Get("quickSlot.empty") : target.Label, target.Keys is not null, false);
        Notify();
    }

    internal void SetHighlighted(bool isHighlighted)
    {
        if (isHighlighted != IsHighlighted)
        {
            IsHighlighted = isHighlighted;
            Notify();
        }
    }

    private void Notify() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
}

/// <summary>원형 퀵슬롯의 내용.</summary>
internal sealed class QuickSlotViewModel
{
    public IReadOnlyList<QuickSlotPiece> Pieces { get; } =
        [.. Enumerable.Range(1, QuickSlotLayout.PieceCount).Select(number => new QuickSlotPiece(number))];

    public void Show(IReadOnlyList<QuickSlotTarget> targets)
    {
        foreach (var target in targets)
        {
            Pieces[target.Number - 1].Show(target);
        }
    }

    /// <param name="number">강조할 조각. 가운데면 null.</param>
    public void Highlight(int? number)
    {
        foreach (var piece in Pieces)
        {
            piece.SetHighlighted(piece.Number == number);
        }
    }
}

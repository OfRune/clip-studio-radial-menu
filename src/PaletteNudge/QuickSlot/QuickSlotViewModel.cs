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

    /// <summary>끌고 있어서 원래 자리의 이름을 흐리게 보일지(FR-051).</summary>
    public bool IsDragged { get; private set; }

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

    internal void SetDragged(bool isDragged)
    {
        if (isDragged != IsDragged)
        {
            IsDragged = isDragged;
            Notify();
        }
    }

    private void Notify() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
}

/// <summary>원에 보일 세트 이름들과 지금 세트(ui-ux FR-054).</summary>
internal sealed record QuickSlotSets(IReadOnlyList<string> Names, string Active);

/// <summary>세트 목록의 한 줄.</summary>
internal sealed record QuickSlotSetRow(string Name, bool IsActive);

/// <summary>원형 퀵슬롯의 내용.</summary>
internal sealed class QuickSlotViewModel : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    public IReadOnlyList<QuickSlotPiece> Pieces { get; } =
        [.. Enumerable.Range(1, QuickSlotLayout.PieceCount).Select(number => new QuickSlotPiece(number))];

    /// <summary>지금 세트의 이름.</summary>
    public string SetName { get; private set; } = "";

    public IReadOnlyList<QuickSlotSetRow> Sets { get; private set; } = [];

    /// <summary>다른 세트가 있어 이전·다음으로 넘길 수 있는지.</summary>
    public bool CanMove => Sets.Count > 1;

    /// <summary>세트 목록을 펼쳤는지.</summary>
    public bool IsListOpen { get; private set; }

    /// <summary>색을 보내지 못한 이유. 없으면 빈 문자열.</summary>
    public string ColorProblem { get; private set; } = "";

    /// <summary>끌고 있는 조각. 없으면 null.</summary>
    public QuickSlotPiece? Dragged { get; private set; }

    /// <summary>끌고 있는 조각의 그림을 둘 왼쪽 위.</summary>
    public Point DragPosition { get; private set; }

    /// <summary>조각과 세트를 새로 보인다. 펼친 세트 목록은 접는다.</summary>
    public void Show(IReadOnlyList<QuickSlotTarget> targets, QuickSlotSets sets)
    {
        foreach (var target in targets)
        {
            Pieces[target.Number - 1].Show(target);
        }

        (SetName, Sets) = (sets.Active, [.. sets.Names.Select(name => new QuickSlotSetRow(name, name == sets.Active))]);
        SetListOpen(false);
    }

    public void ShowColorProblem(string text)
    {
        ColorProblem = text;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
    }

    public void SetListOpen(bool isOpen)
    {
        IsListOpen = isOpen;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
    }

    /// <param name="number">끌고 있는 조각. 끌기가 끝났으면 null.</param>
    /// <param name="moved">누른 지점에서 움직인 만큼. 화면 배율을 적용하기 전 픽셀이다.</param>
    public void Drag(int? number, Vector moved)
    {
        foreach (var piece in Pieces)
        {
            piece.SetDragged(piece.Number == number);
        }

        Dragged = number is { } dragged ? Pieces[dragged - 1] : null;
        // 이름이 있던 자리에서 출발해야 잡은 지점이 유지되고 튀어 보이지 않는다
        DragPosition = Dragged is null ? default : Dragged.LabelPosition + moved;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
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

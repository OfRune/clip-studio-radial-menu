using System.Windows.Controls;
using System.Windows.Media;
using PaletteNudge.QuickSlot;

namespace PaletteNudge.Views;

/// <summary>"화면" 탭의 미리 보기(app-ui FR-059). CSP 위에 뜨는 원형 퀵슬롯을 줄여 보인다.</summary>
public partial class ScreenPreview : UserControl
{
    /// <summary>가장 큰 원(150%)도 미리 보기 안에 들어가는 비율.</summary>
    private const double Shrink = 0.6;

    private readonly QuickSlotViewModel _circle = new();

    public ScreenPreview()
    {
        InitializeComponent();
        Circle.DataContext = _circle;
        ShowSize(QuickSlotScale.Default);
    }

    /// <summary>지금 세트를 보인다. 고른 조각의 색도 볼 수 있게 1번을 강조한다.</summary>
    internal void ShowSlots(IReadOnlyList<QuickSlotTarget> targets, QuickSlotSets sets)
    {
        _circle.Show(targets, sets);
        _circle.Highlight(1);
    }

    internal void ShowSize(int percent)
    {
        var scale = Shrink * percent / 100;
        Circle.LayoutTransform = new ScaleTransform(scale, scale);
    }
}

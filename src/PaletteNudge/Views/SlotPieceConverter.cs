using System.Globalization;
using System.Windows.Data;
using PaletteNudge.QuickSlot;

namespace PaletteNudge.Views;

/// <summary>슬롯 번호를 원에서 그 조각의 모양(Shape)이나 글자 칸의 자리(Left, Top), 안내 표시의 자리(MarkLeft, MarkTop)로 바꾼다. CSP에 뜨는 원과 같은 자리다(ui-ux FR-058).</summary>
internal sealed class SlotPieceConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => parameter switch
    {
        "Left" => QuickSlotLayout.LabelPositionOf((int)value).X,
        "Top" => QuickSlotLayout.LabelPositionOf((int)value).Y,
        "MarkLeft" => QuickSlotLayout.MarkPositionOf((int)value).X,
        "MarkTop" => QuickSlotLayout.MarkPositionOf((int)value).Y,
        _ => QuickSlotLayout.ShapeOf((int)value),
    };

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}

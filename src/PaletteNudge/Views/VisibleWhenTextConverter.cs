using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace PaletteNudge.Views;

/// <summary>글자가 있으면 보이고, 비어 있으면 자리도 차지하지 않게 숨긴다. 안내와 그 버튼을 함께 숨길 때 쓴다.</summary>
internal sealed class VisibleWhenTextConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is string { Length: > 0 } ? Visibility.Visible : Visibility.Collapsed;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

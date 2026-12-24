using System.Windows;
using System.Windows.Controls;

namespace PaletteNudge.Views;

/// <summary>자식 글자가 자리의 높이에 다 들어가도록 글자 크기를 줄인다. 가장 작은 크기로도 넘치면 자식의 줄임표로 보인다(ui-ux FR-037).</summary>
internal sealed class FitText : Decorator
{
    public static readonly DependencyProperty LargestProperty =
        DependencyProperty.Register(nameof(Largest), typeof(double), typeof(FitText), new FrameworkPropertyMetadata(12.0, FrameworkPropertyMetadataOptions.AffectsMeasure));

    /// <summary>글자 크기의 한계. 이보다 작으면 읽기 어렵다.</summary>
    private const double Smallest = 8;

    /// <summary>짧은 글자에 쓰는 크기.</summary>
    public double Largest
    {
        get => (double)GetValue(LargestProperty);
        set => SetValue(LargestProperty, value);
    }

    protected override Size MeasureOverride(Size constraint)
    {
        if (Child is not TextBlock text)
        {
            return base.MeasureOverride(constraint);
        }

        for (var size = Largest; ; size--)
        {
            text.FontSize = size;
            text.Measure(new Size(constraint.Width, double.PositiveInfinity));
            if (text.DesiredSize.Height <= constraint.Height || size - 1 < Smallest)
            {
                break;
            }
        }

        return base.MeasureOverride(constraint);
    }
}

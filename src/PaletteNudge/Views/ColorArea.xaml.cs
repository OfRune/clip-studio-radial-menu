using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using PaletteNudge.QuickSlot;

namespace PaletteNudge.Views;

/// <summary>
/// 원 가운데의 색 영역(ui-ux FR-050). 누른 채 끄는 동안에는 미리보기만 바꾸고, 떼면 그 자리를 알린다.
/// </summary>
public partial class ColorArea : UserControl
{
    private Color _hue = ColorPalette.HueStops[0];

    /// <summary>누르고 있는 부분(사각형이나 막대). 누르고 있지 않으면 null.</summary>
    private Grid? _pressed;
    private Point _at;
    private bool _isReady = true;

    public ColorArea()
    {
        InitializeComponent();
        ShadeWhite.Fill = Gradient(new Point(ColorPalette.Edge, 0), new Point(ColorPalette.Width - ColorPalette.Edge, 0), [Colors.White, Color.FromArgb(0, 255, 255, 255)]);
        ShadeBlack.Fill = Gradient(new Point(0, ColorPalette.Edge), new Point(0, ColorPalette.Height - ColorPalette.Edge), [Color.FromArgb(0, 0, 0, 0), Colors.Black]);
        HueBar.Fill = Gradient(new Point(0, ColorPalette.Edge), new Point(0, ColorPalette.Height - ColorPalette.Edge), ColorPalette.HueStops);
        ShowHue(ColorPalette.Edge);
        ShowShade(new Point(ColorPalette.Width - ColorPalette.Edge, ColorPalette.Edge));
    }

    /// <summary>눌러서 고르기 시작했다.</summary>
    public event Action? Pressed;

    /// <summary>뗐다. 값은 고른 색이 있는 화면 좌표(물리 픽셀)다.</summary>
    internal event Action<(int X, int Y)>? Picked;

    internal Color PreviewColor => ((SolidColorBrush)Preview.Background).Color;

    /// <summary>위치 표시를 보이고 누름을 받을지.</summary>
    internal void SetReady(bool isReady)
    {
        _isReady = isReady;
        ShadeMarks.Visibility = HueMarks.Visibility = isReady ? Visibility.Visible : Visibility.Hidden;
    }

    internal void Press(Grid part, Point at)
    {
        if (!_isReady)
        {
            return;
        }

        _pressed = part;
        Pressed?.Invoke();
        // 밖으로 끌고 나가도 이어서 받는다
        CaptureMouse();
        Move(at);
    }

    internal void Move(Point at)
    {
        if (_pressed is null)
        {
            return;
        }

        _at = ColorPalette.Clamp(at, _pressed.Width);
        if (_pressed == Hue)
        {
            ShowHue(_at.Y);
        }
        else
        {
            ShowShade(_at);
        }
    }

    internal void Release()
    {
        if (_pressed is { } part)
        {
            _pressed = null;
            var point = part.PointToScreen(_at);
            Picked?.Invoke(((int)Math.Floor(point.X), (int)Math.Floor(point.Y)));
        }

        ReleaseMouseCapture();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_pressed is not null)
        {
            Move(e.GetPosition(_pressed));
        }
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        e.Handled = true;
        if (_pressed is not null)
        {
            Move(e.GetPosition(_pressed));
        }

        Release();
    }

    /// <summary>떼기 전에 누름이 끊기면 색을 정하지 않는다.</summary>
    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        base.OnLostMouseCapture(e);
        _pressed = null;
    }

    private static LinearGradientBrush Gradient(Point start, Point end, IReadOnlyList<Color> colors)
    {
        var stops = colors.Select((color, index) => new GradientStop(color, (double)index / (colors.Count - 1)));
        var brush = new LinearGradientBrush(new GradientStopCollection(stops), start, end) { MappingMode = BrushMappingMode.Absolute };
        brush.Freeze();
        return brush;
    }

    private void OnShadePressed(object sender, MouseButtonEventArgs e) => OnPressed(Shade, e);

    private void OnHuePressed(object sender, MouseButtonEventArgs e) => OnPressed(Hue, e);

    private void OnPressed(Grid part, MouseButtonEventArgs e)
    {
        // 원 창이 조각을 누른 것으로 보지 않게 한다
        e.Handled = true;
        Press(part, e.GetPosition(part));
    }

    /// <summary>막대에서 고른 색상을 사각형에 반영하고 미리 보인다.</summary>
    private void ShowHue(double y)
    {
        _hue = ColorPalette.HueAt(y);
        ShadeHue.Fill = new SolidColorBrush(_hue);
        Canvas.SetTop(HueMark, y - HueMark.Height / 2);
        ShowPreview(_hue);
    }

    private void ShowShade(Point at)
    {
        Canvas.SetLeft(ShadeMark, at.X - ShadeMark.Width / 2);
        Canvas.SetTop(ShadeMark, at.Y - ShadeMark.Height / 2);
        ShowPreview(ColorPalette.ColorAt(_hue, at));
    }

    private void ShowPreview(Color color) => Preview.Background = new SolidColorBrush(color);
}

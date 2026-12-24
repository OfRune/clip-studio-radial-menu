using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using PaletteNudge.QuickSlot;

namespace PaletteNudge.Views;

/// <summary>
/// 원 가운데의 색 영역(ui-ux FR-050). 고리는 사각형의 색상만 바꾸고, 어디서 떼든 사각형의 표시가 있는 자리를 알린다.
/// 지금 고른 색은 표시 안으로 보이고, 누르고 있는 동안에는 표시 위쪽에 크게 보인다.
/// </summary>
public partial class ColorArea : UserControl
{
    /// <summary>표시에서 크게 보이는 색의 가운데까지의 거리.</summary>
    private const double BubbleDistance = 40;

    private Color _hue;

    /// <summary>누르고 있는 부분(사각형이나 고리). 누르고 있지 않으면 null.</summary>
    private Grid? _pressed;

    /// <summary>사각형에서 고른 자리.</summary>
    private Point _at;
    private bool _isReady = true;

    public ColorArea()
    {
        InitializeComponent();
        const double end = ColorPalette.Side - ColorPalette.Edge;
        ShadeWhite.Fill = Gradient(new Point(ColorPalette.Edge, 0), new Point(end, 0), Colors.White, Color.FromArgb(0, 255, 255, 255));
        ShadeBlack.Fill = Gradient(new Point(0, ColorPalette.Edge), new Point(0, end), Color.FromArgb(0, 0, 0, 0), Colors.Black);
        HueRing.Fill = new ImageBrush(ColorPalette.DrawHues());
        // 테두리가 색을 덮지 않게 그 폭의 절반만큼 바깥에 그린다
        HueRing.Data = Ring(ColorPalette.RingInner - 0.5, ColorPalette.RingOuter + 0.5);
        HueGrab.Data = Ring(ColorPalette.GrabInner, ColorPalette.GrabOuter);
        ShowHue(0);
        ShowShade(new Point(end, ColorPalette.Edge));
    }

    /// <summary>눌러서 고르기 시작했다.</summary>
    public event Action? Pressed;

    /// <summary>뗐다. 값은 사각형의 표시가 있는 화면 좌표(물리 픽셀)다.</summary>
    internal event Action<(int X, int Y)>? Picked;

    /// <summary>사각형의 표시가 있는 자리의 색.</summary>
    internal Color SelectedColor => ColorPalette.ColorAt(_hue, _at);

    /// <summary>사각형의 표시를 보이고 누름을 받을지.</summary>
    internal void SetReady(bool isReady)
    {
        _isReady = isReady;
        ShadeMark.Visibility = isReady ? Visibility.Visible : Visibility.Hidden;
    }

    internal void Press(Grid part, Point at)
    {
        if (!_isReady)
        {
            return;
        }

        _pressed = part;
        Bubble.Visibility = Visibility.Visible;
        Pressed?.Invoke();
        // 밖으로 끌고 나가도 이어서 받는다
        CaptureMouse();
        Move(at);
    }

    internal void Move(Point at)
    {
        if (_pressed == Hue)
        {
            ShowHue(ColorPalette.DegreesAt(at));
        }
        else if (_pressed == Shade)
        {
            ShowShade(ColorPalette.Clamp(at));
        }
    }

    internal void Release()
    {
        if (_pressed is not null)
        {
            EndPress();
            var point = Shade.PointToScreen(_at);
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
        EndPress();
    }

    private static LinearGradientBrush Gradient(Point start, Point end, Color from, Color to)
    {
        var brush = new LinearGradientBrush(from, to, start, end) { MappingMode = BrushMappingMode.Absolute };
        brush.Freeze();
        return brush;
    }

    private static CombinedGeometry Ring(double inner, double outer)
    {
        var center = new Point(ColorPalette.Center, ColorPalette.Center);
        var ring = new CombinedGeometry(GeometryCombineMode.Exclude, new EllipseGeometry(center, outer, outer), new EllipseGeometry(center, inner, inner));
        ring.Freeze();
        return ring;
    }

    private static void MoveMark(Grid mark, Point at)
    {
        Canvas.SetLeft(mark, at.X - mark.Width / 2);
        Canvas.SetTop(mark, at.Y - mark.Height / 2);
    }

    private void EndPress()
    {
        _pressed = null;
        Bubble.Visibility = Visibility.Hidden;
    }

    private void OnShadePressed(object sender, MouseButtonEventArgs e) => OnPressed(Shade, e);

    private void OnHuePressed(object sender, MouseButtonEventArgs e) => OnPressed(Hue, e);

    private void OnPressed(Grid part, MouseButtonEventArgs e)
    {
        // 원 창이 조각을 누른 것으로 보지 않게 한다
        e.Handled = true;
        Press(part, e.GetPosition(part));
    }

    /// <summary>사각형의 색상을 바꾼다. 사각형의 표시는 그 자리에 둔다.</summary>
    private void ShowHue(double degrees)
    {
        _hue = ColorPalette.HueAt(degrees);
        ShadeHue.Fill = new SolidColorBrush(_hue);
        MoveMark(HueMark, ColorPalette.RingPointAt(degrees));
        BubbleColor.Fill = new SolidColorBrush(SelectedColor);
    }

    private void ShowShade(Point at)
    {
        _at = at;
        MoveMark(ShadeMark, at);
        MoveMark(Bubble, at - new Vector(0, BubbleDistance));
        BubbleColor.Fill = new SolidColorBrush(SelectedColor);
    }
}

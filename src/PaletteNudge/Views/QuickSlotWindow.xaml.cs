using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using PaletteNudge.QuickSlot;

namespace PaletteNudge.Views;

/// <summary>
/// 커서 둘레에 여는 원형 퀵슬롯(ui-ux FR-037, FR-039). 입력을 받아도 활성 창이 되지 않아 CSP가 활성 창으로 남는다.
/// 위치는 화면 배율과 상관없이 물리 픽셀로 다룬다.
/// </summary>
public partial class QuickSlotWindow : Window, IQuickSlotView
{
    // Windows가 최소화한 창을 두는 좌표. 어느 모니터에도 걸리지 않는다
    private const int OffScreen = -32000;

    private readonly QuickSlotViewModel _content = new();
    private bool _isClosed;

    /// <summary>아직 세트를 넘기지 않은 휠의 양. 한 눈금보다 잘게 보내는 마우스가 있다.</summary>
    private int _wheel;

    /// <summary>지금 창에 적용한 배율.</summary>
    private double _scale = 1;

    public QuickSlotWindow()
    {
        InitializeComponent();
        DataContext = _content;
        InactiveWindow.Attach(this);
        Closed += (_, _) => _isClosed = true;
        MouseLeftButtonDown += (_, e) => Press(PieceAt(e));
        MouseLeftButtonUp += (_, _) =>
        {
            Released?.Invoke();
            ReleaseMouseCapture();
        };
        LostMouseCapture += (_, _) => PressLost?.Invoke();
        Colors.Pressed += () =>
        {
            _content.ShowColorProblem("");
            ColorPressed?.Invoke();
        };
        Colors.Picked += point => ColorPicked?.Invoke(point);
    }

    /// <inheritdoc />
    public event Action<int>? SetMoved;

    /// <inheritdoc />
    public event Action<string>? SetPicked;

    /// <inheritdoc />
    public bool IsListOpen => _content.IsListOpen;

    /// <inheritdoc />
    public event Action<int?>? Pressed;

    /// <inheritdoc />
    public event Action? Released;

    /// <inheritdoc />
    public event Action? PressLost;

    /// <inheritdoc />
    public event Action? ColorPressed;

    /// <inheritdoc />
    public event Action<(int X, int Y)>? ColorPicked;

    /// <summary>고른 크기(%). 다음에 원을 열 때부터 쓴다(ui-ux FR-057).</summary>
    internal int Percent { get; set; } = QuickSlotScale.Default;

    private nint Handle => new WindowInteropHelper(this).EnsureHandle();

    /// <summary>
    /// 화면 밖에서 한 번 그려 둔다. 처음 그릴 때는 0.5초 넘게 걸려서, 미리 해 두지 않으면 첫 원이 늦게 뜬다(FR-037의 0.1초). 앱이 이미 끝나 창이 닫혔으면 아무것도 하지 않는다.
    /// </summary>
    internal void Prepare()
    {
        if (IsVisible || _isClosed)
        {
            return;
        }

        NativeMethods.MoveWindow(Handle, OffScreen, OffScreen);
        Show();
        Dispatcher.Invoke(() => { }, DispatcherPriority.Loaded);
        Hide();
    }

    QuickSlotCircle IQuickSlotView.Open(IReadOnlyList<QuickSlotTarget> targets, QuickSlotSets sets, (int X, int Y) cursor)
    {
        _wheel = 0;
        _content.Show(targets, sets);
        _content.ShowColorProblem("");
        // 늘 위에 있는 다른 창(오버레이)보다 위로 올린다
        (Topmost, Topmost) = (false, true);
        Place(cursor);
        Show();
        // 그리기까지 마치고 돌아가서, 원이 보일 때까지 걸린 시간을 잴 수 있게 한다
        Dispatcher.Invoke(() => { }, DispatcherPriority.Loaded);
        var (x, y, width, _) = NativeMethods.GetWindowBounds(Handle);
        var scale = width / QuickSlotLayout.Size;
        return new QuickSlotCircle(x + width / 2.0, y + width / 2.0, QuickSlotLayout.InnerRadius * scale, QuickSlotLayout.OuterRadius * scale);
    }

    void IQuickSlotView.Show(IReadOnlyList<QuickSlotTarget> targets, QuickSlotSets sets) => _content.Show(targets, sets);

    void IQuickSlotView.Highlight(int? number) => _content.Highlight(number);

    void IQuickSlotView.ShowDrag(int? number, (int X, int Y) moved)
    {
        var scale = NativeMethods.GetWindowBounds(Handle).Width / QuickSlotLayout.Size;
        _content.Drag(number, new Vector(moved.X, moved.Y) / scale);
    }

    void IQuickSlotView.SetColorReady(bool isReady)
    {
        Colors.SetReady(isReady);
        // 표시가 지워진 화면을 그린 뒤에 돌아간다
        Dispatcher.Invoke(() => { }, DispatcherPriority.Loaded);
    }

    void IQuickSlotView.ShowColorProblem(string text) => _content.ShowColorProblem(text);

    void IQuickSlotView.Hide() => Hide();

    /// <summary>원 위의 휠을 받는다. 위로 굴리면 이전 세트, 아래로 굴리면 다음 세트이고, 목록을 펼쳤으면 목록을 움직인다(FR-054).</summary>
    protected override void OnPreviewMouseWheel(MouseWheelEventArgs e)
    {
        base.OnPreviewMouseWheel(e);
        e.Handled = true;
        if (IsListOpen)
        {
            SetList.ScrollToVerticalOffset(SetList.VerticalOffset - QuickSlotLayout.SetRowHeight * e.Delta / Mouse.MouseWheelDeltaForOneLine);
            return;
        }

        // 방향을 바꾸면 반대쪽으로 남은 양은 버린다
        _wheel = Math.Sign(_wheel) == -Math.Sign(e.Delta) ? e.Delta : _wheel + e.Delta;
        while (Math.Abs(_wheel) >= Mouse.MouseWheelDeltaForOneLine)
        {
            var direction = Math.Sign(_wheel);
            _wheel -= direction * Mouse.MouseWheelDeltaForOneLine;
            SetMoved?.Invoke(-direction);
        }
    }

    /// <summary>펼친 목록 밖을 누르면 목록만 접고, 누른 곳의 조각이나 버튼은 동작하지 않게 한다.</summary>
    protected override void OnPreviewMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnPreviewMouseLeftButtonDown(e);
        if (IsListOpen && !SetList.IsAncestorOf((DependencyObject)e.OriginalSource))
        {
            _content.SetListOpen(false);
            e.Handled = true;
        }
    }

    private void OnPreviousSetClick(object sender, RoutedEventArgs e) => SetMoved?.Invoke(-1);

    private void OnNextSetClick(object sender, RoutedEventArgs e) => SetMoved?.Invoke(1);

    private void OnSetNameClick(object sender, RoutedEventArgs e)
    {
        _content.SetListOpen(true);
        // 목록이 길어도 지금 세트가 보이게 한다
        SetList.UpdateLayout();
        SetList.ScrollToVerticalOffset(QuickSlotLayout.SetRowHeight * _content.Sets.TakeWhile(row => !row.IsActive).Count());
    }

    private void OnSetClick(object sender, RoutedEventArgs e)
    {
        _content.SetListOpen(false);
        SetPicked?.Invoke(((QuickSlotSetRow)((FrameworkElement)sender).DataContext).Name);
    }

    private void Press(int? number)
    {
        Pressed?.Invoke(number);
        if (number is not null)
        {
            // 원 밖으로 끌고 나가서 떼도 알 수 있게 한다
            CaptureMouse();
        }
    }

    /// <summary>누른 곳의 조각 번호. 가운데면 null.</summary>
    private static int? PieceAt(MouseButtonEventArgs e) => ((e.OriginalSource as FrameworkElement)?.DataContext as QuickSlotPiece)?.Number;

    private void Place((int X, int Y) cursor)
    {
        if (QuickSlotLayout.MonitorAt(NativeMethods.GetMonitors(), cursor) is not { } monitor)
        {
            return;
        }

        // 먼저 그 모니터 안으로 옮겨야 창 크기가 그 모니터의 화면 배율로 바뀐다
        NativeMethods.MoveWindow(Handle, monitor.Left, monitor.Top);
        var (_, _, width, height) = NativeMethods.GetWindowBounds(Handle);
        Resize(QuickSlotScale.Fit(Percent / 100.0, monitor, width / _scale, height / _scale));
        (_, _, width, height) = NativeMethods.GetWindowBounds(Handle);
        var (x, y) = QuickSlotLayout.Place(monitor, cursor, width, height);
        NativeMethods.MoveWindow(Handle, x, y);
    }

    /// <summary>원과 세트 줄을 같은 비율로 키우거나 줄인다. 누르는 영역은 창의 폭으로 계산하므로 함께 바뀐다.</summary>
    private void Resize(double scale)
    {
        if (scale == _scale)
        {
            return;
        }

        _scale = scale;
        Root.LayoutTransform = new ScaleTransform(scale, scale);
        (Width, Height) = (QuickSlotLayout.Size * scale, QuickSlotLayout.Height * scale);
    }
}

using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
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

    public QuickSlotWindow()
    {
        InitializeComponent();
        DataContext = _content;
        InactiveWindow.Attach(this);
        Closed += (_, _) => _isClosed = true;
        MouseLeftButtonDown += (_, e) => _pressed?.Invoke(PieceAt(e));
        MouseLeftButtonUp += (_, e) => _released?.Invoke(PieceAt(e));
    }

    private event Action<int?>? _pressed;

    private event Action<int?>? _released;

    event Action<int?>? IQuickSlotView.Pressed
    {
        add => _pressed += value;
        remove => _pressed -= value;
    }

    event Action<int?>? IQuickSlotView.Released
    {
        add => _released += value;
        remove => _released -= value;
    }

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

    QuickSlotCircle IQuickSlotView.Open(IReadOnlyList<QuickSlotTarget> targets, (int X, int Y) cursor)
    {
        _content.Show(targets);
        // 늘 위에 있는 다른 창(오버레이)보다 위로 올린다
        (Topmost, Topmost) = (false, true);
        Place(cursor);
        Show();
        // 그리기까지 마치고 돌아가서, 원이 보일 때까지 걸린 시간을 잴 수 있게 한다
        Dispatcher.Invoke(() => { }, DispatcherPriority.Loaded);
        var (x, y, width, height) = NativeMethods.GetWindowBounds(Handle);
        var scale = width / QuickSlotLayout.Size;
        return new QuickSlotCircle(x + width / 2.0, y + height / 2.0, QuickSlotLayout.InnerRadius * scale, QuickSlotLayout.OuterRadius * scale);
    }

    void IQuickSlotView.Highlight(int? number) => _content.Highlight(number);

    void IQuickSlotView.Hide() => Hide();

    /// <summary>누르거나 뗀 곳의 조각 번호. 가운데면 null.</summary>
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
        var (x, y) = QuickSlotLayout.Place(monitor, cursor, width, height);
        NativeMethods.MoveWindow(Handle, x, y);
    }
}

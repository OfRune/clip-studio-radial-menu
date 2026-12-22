using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using PaletteNudge.Overlay;
using PaletteNudge.Settings;

namespace PaletteNudge.Views;

/// <summary>
/// 슬롯 8개의 연결 상태를 CSP 위에 보이는 작은 창(mapping-overlay FR-009, FR-010, ui-ux FR-045).
/// 누르거나 마우스를 올려도 활성 창이 되지 않아, CSP가 활성 창으로 남고 슬롯 키가 계속 동작한다.
/// 위치는 화면 배율과 상관없이 물리 픽셀로 옮기고 저장한다.
/// </summary>
public partial class OverlayWindow : Window
{
    private readonly OverlayViewModel _overlay;
    private (int X, int Y)? _dragOffset;

    internal OverlayWindow(OverlayViewModel overlay)
    {
        InitializeComponent();
        _overlay = overlay;
        DataContext = overlay;
        SourceInitialized += (_, _) =>
        {
            var source = (HwndSource)PresentationSource.FromVisual(this);
            NativeMethods.MakeNoActivate(source.Handle);
            source.AddHook(KeepInactive);
        };
        // 크기가 정해진 뒤에야 가운데에 둘 수 있다. 아이콘 크기를 바꿔도 다시 맞춘다
        SizeChanged += (_, _) => Place();
    }

    /// <summary>제목 표시줄로 옮긴 위치. 저장할 곳이 받는다.</summary>
    internal event Action<OverlayPosition>? Moved;

    /// <summary>우클릭 메뉴의 "설정 열기"를 눌렀다.</summary>
    internal event EventHandler? OpenSettingsRequested;

    /// <summary>우클릭 메뉴의 "끄기"를 눌렀다.</summary>
    internal event EventHandler? TurnOffRequested;

    private nint Handle => new WindowInteropHelper(this).Handle;

    /// <summary>저장한 위치나 기본 위치로 옮긴다. 위치를 초기화한 뒤에도 부른다.</summary>
    internal void Place()
    {
        if (Handle == 0)
        {
            return;
        }

        var (_, _, width, height) = NativeMethods.GetWindowBounds(Handle);
        if (width == 0 || height == 0)
        {
            // 크기를 아직 모르거나 읽지 못했다. 크기가 정해지면 다시 부른다
            return;
        }

        var (x, y) = OverlayPlacement.Place(NativeMethods.GetMonitors(), _overlay.Settings.Position, width, height);
        NativeMethods.MoveWindow(Handle, x, y);
    }

    // 창을 눌러도 활성 창이 바뀌지 않게 한다. 바뀌면 CSP가 활성 창이 아니게 되어 슬롯 키 등록이 풀린다(FR-005)
    private static nint KeepInactive(nint window, int message, nint wParam, nint lParam, ref bool handled)
    {
        if (message == NativeMethods.MouseActivateMessage)
        {
            handled = true;
            return NativeMethods.NoActivate;
        }

        return 0;
    }

    private void OnMouseEnter(object sender, MouseEventArgs e) => TitleBar.Visibility = Visibility.Visible;

    private void OnMouseLeave(object sender, MouseEventArgs e)
    {
        if (_dragOffset is null)
        {
            TitleBar.Visibility = Visibility.Hidden;
        }
    }

    // DragMove는 창을 활성으로 만들 수 있어 직접 옮긴다
    private void OnTitleDown(object sender, MouseButtonEventArgs e)
    {
        var (cursorX, cursorY) = NativeMethods.GetCursorPosition();
        var (x, y, _, _) = NativeMethods.GetWindowBounds(Handle);
        _dragOffset = (cursorX - x, cursorY - y);
        TitleBar.CaptureMouse();
        e.Handled = true;
    }

    private void OnTitleMove(object sender, MouseEventArgs e)
    {
        if (_dragOffset is { } offset)
        {
            var (cursorX, cursorY) = NativeMethods.GetCursorPosition();
            NativeMethods.MoveWindow(Handle, cursorX - offset.X, cursorY - offset.Y);
        }
    }

    private void OnTitleUp(object sender, MouseButtonEventArgs e)
    {
        if (_dragOffset is null)
        {
            return;
        }

        _dragOffset = null;
        TitleBar.ReleaseMouseCapture();
        var (x, y, _, _) = NativeMethods.GetWindowBounds(Handle);
        Moved?.Invoke(new OverlayPosition(NativeMethods.MonitorNameOf(Handle), x, y));
        if (!IsMouseOver)
        {
            TitleBar.Visibility = Visibility.Hidden;
        }
    }

    private void OnOpenSettingsClick(object sender, RoutedEventArgs e) => OpenSettingsRequested?.Invoke(this, EventArgs.Empty);

    private void OnTurnOffClick(object sender, RoutedEventArgs e) => TurnOffRequested?.Invoke(this, EventArgs.Empty);
}

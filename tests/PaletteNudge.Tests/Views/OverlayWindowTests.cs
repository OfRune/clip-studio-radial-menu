using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using PaletteNudge.Logging;
using PaletteNudge.Overlay;
using PaletteNudge.Settings;
using PaletteNudge.Slots;
using PaletteNudge.Views;

namespace PaletteNudge.Tests.Views;

/// <summary>오버레이 창(mapping-overlay FR-009, ui-ux FR-045).</summary>
public class OverlayWindowTests
{
    [Fact]
    public void 눌러도_활성_창이_되지_않는_창으로_띄우고_아이콘_여덟_개를_보인다()
    {
        RunOnStaThread(() =>
        {
            var window = Open();

            Assert.True(NativeMethods.IsNoActivate(new WindowInteropHelper(window).Handle));
            Assert.False(window.IsActive);
            Assert.Equal((false, true), (window.ShowInTaskbar, window.Topmost));
            Assert.Equal(8, window.IconList.Items.Count);
            window.Close();
        });
    }

    [Fact]
    public void 아이콘_위는_마우스를_받고_아이콘_사이_틈과_숨긴_제목_표시줄_자리는_아래로_통과한다()
    {
        RunOnStaThread(() =>
        {
            var window = Open();
            var first = (FrameworkElement)window.IconList.ItemContainerGenerator.ContainerFromIndex(0);

            Assert.NotNull(HitAt(window, first, new Point(first.ActualWidth / 2, first.ActualHeight / 2)));
            // 아이콘은 사방 2픽셀을 띄우므로 오른쪽 끝 1픽셀은 다음 아이콘과의 틈이다
            Assert.Null(HitAt(window, first, new Point(first.ActualWidth - 1, first.ActualHeight / 2)));
            Assert.Null(HitAt(window, window.TitleBar, new Point(4, 4)));
            window.Close();
        });
    }

    // 마우스 입력과 같게 보이지 않는 요소는 빼고 찾는다
    private static IInputElement? HitAt(Window window, UIElement element, Point point) =>
        window.InputHitTest(element.TranslatePoint(point, window));

    [Fact]
    public void 우클릭_메뉴의_설정_열기와_끄기를_알린다()
    {
        RunOnStaThread(() =>
        {
            var window = Open();
            var (opened, turnedOff) = (0, 0);
            window.OpenSettingsRequested += (_, _) => opened++;
            window.TurnOffRequested += (_, _) => turnedOff++;

            window.OpenSettingsItem.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            window.TurnOffItem.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));

            Assert.Equal((1, 1), (opened, turnedOff));
            Assert.Equal(["설정 열기", "오버레이 끄기"], new[] { window.OpenSettingsItem, window.TurnOffItem }.Select(item => item.Header));
            window.Close();
        });
    }

    private static OverlayWindow Open()
    {
        var slots = new SlotListViewModel(new SlotSettings?[SlotListViewModel.SlotCount], NullLog.Instance);
        var window = new OverlayWindow(new OverlayViewModel(slots, new OverlaySettings(), _ => Task.CompletedTask));
        window.Show();
        Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
        return window;
    }

    // WPF 창은 STA 스레드에서만 만들 수 있다
    private static void RunOnStaThread(Action action)
    {
        Exception? error = null;
        var thread = new Thread(() =>
        {
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
            error = Record.Exception(action);
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (error is not null)
        {
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Throw(error);
        }
    }
}

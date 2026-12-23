using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using PaletteNudge.QuickSlot;
using PaletteNudge.Relay;
using PaletteNudge.Views;

namespace PaletteNudge.Tests.Views;

/// <summary>원형 퀵슬롯 창(ui-ux FR-037, FR-039).</summary>
public class QuickSlotWindowTests
{
    [Fact]
    public void 활성_창이_되지_않는_창으로_화면_안에_열고_원_안만_입력을_받으며_닫았다_다시_열_수_있다()
    {
        RunOnStaThread(() =>
        {
            var window = new QuickSlotWindow();
            IQuickSlotView view = window;
            var monitor = NativeMethods.GetMonitors().First(area => area.IsPrimary);

            var circle = view.Open(Targets(), (monitor.Left + 1, monitor.Top + 1));

            var handle = new WindowInteropHelper(window).Handle;
            var (x, y, width, height) = NativeMethods.GetWindowBounds(handle);
            Assert.Equal((monitor.Left, monitor.Top), (x, y));
            Assert.Equal((x + width / 2.0, y + height / 2.0), (circle.CenterX, circle.CenterY));
            Assert.Equal((true, false, true), (NativeMethods.IsNoActivate(handle), window.IsActive, window.IsVisible));

            Assert.NotNull(window.InputHitTest(new Point(QuickSlotLayout.Center, QuickSlotLayout.Center)));
            Assert.NotNull(window.InputHitTest(new Point(QuickSlotLayout.Center, 20)));
            Assert.Null(window.InputHitTest(new Point(8, 8)));
            Assert.Equal((QuickSlotLayout.OuterRadius * width / QuickSlotLayout.Size, false), (circle.OuterRadius, circle.Contains((x + 8, y + 8))));

            view.Hide();
            Assert.False(window.IsVisible);
            view.Open(Targets(), (monitor.Left + 600, monitor.Top + 500));
            Assert.True(window.IsVisible);
            window.Close();
        });
    }

    [Fact]
    public void 누르고_뗀_곳의_조각_번호를_알리고_가운데면_번호가_없다()
    {
        RunOnStaThread(() =>
        {
            var window = new QuickSlotWindow();
            IQuickSlotView view = window;
            var monitor = NativeMethods.GetMonitors().First(area => area.IsPrimary);
            view.Open(Targets(), (monitor.Left + 600, monitor.Top + 500));
            var got = new List<string>();
            view.Pressed += number => got.Add($"누름 {number}");
            view.Released += number => got.Add($"뗌 {number}");

            Raise(window, new Point(QuickSlotLayout.Center, 20), Mouse.MouseDownEvent);
            Raise(window, new Point(QuickSlotLayout.Center, QuickSlotLayout.Size - 20), Mouse.MouseUpEvent);
            Raise(window, new Point(QuickSlotLayout.Center, QuickSlotLayout.Center), Mouse.MouseDownEvent);

            Assert.Equal(["누름 1", "뗌 5", "누름 "], got);
            window.Close();
        });
    }

    private static void Raise(QuickSlotWindow window, Point point, RoutedEvent routed) =>
        ((UIElement)window.InputHitTest(point)).RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = routed });

    [Fact]
    public void 미리_그릴_때는_화면에_보이지_않고_숨기며_그_뒤에는_커서_자리에_연다()
    {
        RunOnStaThread(() =>
        {
            var window = new QuickSlotWindow();
            var monitors = NativeMethods.GetMonitors();
            var monitor = monitors.First(area => area.IsPrimary);
            var shownAt = new List<(int X, int Y, int Width, int Height)>();
            window.IsVisibleChanged += (_, _) => shownAt.Add(NativeMethods.GetWindowBounds(new WindowInteropHelper(window).Handle));

            window.Prepare();

            Assert.False(window.IsVisible);
            Assert.NotEmpty(shownAt);
            Assert.All(shownAt, at => Assert.DoesNotContain(monitors, area => at.X + at.Width > area.Left && at.X < area.Right));

            var circle = ((IQuickSlotView)window).Open(Targets(), ((monitor.Left + monitor.Right) / 2, (monitor.Top + monitor.Bottom) / 2));
            Assert.InRange(circle.CenterX, monitor.Left, monitor.Right);
            window.Close();
            window.Prepare();
            Assert.False(window.IsVisible);
        });
    }

    [Fact]
    public void 조각에_이름을_보이고_보낼_수_없는_조각은_비어_보이며_강조는_하나만_한다()
    {
        var content = new QuickSlotViewModel();
        content.Show(Targets());

        Assert.Equal(["펜", "비어 있음", "지운 붓"], content.Pieces.Take(3).Select(piece => piece.Label));
        Assert.Equal([true, false, false], content.Pieces.Take(3).Select(piece => piece.IsReady));

        content.Highlight(1);
        content.Highlight(3);
        Assert.Equal([3], content.Pieces.Where(piece => piece.IsHighlighted).Select(piece => piece.Number));
        content.Show(Targets());
        Assert.DoesNotContain(content.Pieces, piece => piece.IsHighlighted);
    }

    private static IReadOnlyList<QuickSlotTarget> Targets() =>
    [
        new QuickSlotTarget(1, "펜", new KeySequence("펜", [0x7C]), ""),
        new QuickSlotTarget(2, "", null, ""),
        new QuickSlotTarget(3, "지운 붓", null, "없음"),
        .. Enumerable.Range(4, 5).Select(number => new QuickSlotTarget(number, "", null, "")),
    ];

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

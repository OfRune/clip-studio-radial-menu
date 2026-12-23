using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using PaletteNudge.QuickSlot;
using PaletteNudge.Relay;
using PaletteNudge.Views;

namespace PaletteNudge.Tests.Views;

/// <summary>원형 퀵슬롯 창(ui-ux FR-037, FR-039, FR-051, FR-054).</summary>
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

            var circle = view.Open(Targets(), Sets(3), (monitor.Left + 1, monitor.Top + 1));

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
            view.Open(Targets(), Sets(3), (monitor.Left + 600, monitor.Top + 500));
            Assert.True(window.IsVisible);
            window.Close();
        });
    }

    [Fact]
    public void 누른_곳의_조각_번호를_알리고_가운데면_번호가_없으며_뗀_것도_알린다()
    {
        RunOnStaThread(() =>
        {
            var window = new QuickSlotWindow();
            IQuickSlotView view = window;
            var monitor = NativeMethods.GetMonitors().First(area => area.IsPrimary);
            view.Open(Targets(), Sets(3), (monitor.Left + 600, monitor.Top + 500));
            var got = new List<string>();
            view.Pressed += number => got.Add($"누름 {number}");
            view.Released += () => got.Add("뗌");

            Raise(window, new Point(QuickSlotLayout.Center, 20), Mouse.MouseDownEvent);
            Raise(window, new Point(QuickSlotLayout.Center, QuickSlotLayout.Size - 20), Mouse.MouseUpEvent);
            Raise(window, new Point(QuickSlotLayout.Center, QuickSlotLayout.Center), Mouse.MouseDownEvent);

            Assert.Equal(["누름 1", "뗌", "누름 "], got);
            window.Close();
        });
    }

    [Fact]
    public void 휠은_한_눈금이_모일_때마다_위는_이전_아래는_다음_세트로_넘긴다()
    {
        RunOnStaThread(() =>
        {
            var window = Open(setCount: 3);
            var moved = new List<int>();
            window.SetMoved += moved.Add;

            Assert.True(Wheel(window, 60));
            Assert.Empty(moved);
            Wheel(window, 60);
            Assert.Equal([-1], moved);
            Wheel(window, -240);
            Assert.Equal([-1, 1, 1], moved);
            Wheel(window, 90);
            Wheel(window, -30);
            Wheel(window, -60);
            Assert.Equal(3, moved.Count);
            Wheel(window, -30);
            Assert.Equal([-1, 1, 1, 1], moved);
            window.Close();
        });
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, true)]
    public void 가운데에_지금_세트_이름을_보이고_버튼으로_넘기며_하나뿐이면_누를_수_없다(int count, bool canMove)
    {
        RunOnStaThread(() =>
        {
            var window = Open(count);
            var moved = new List<int>();
            window.SetMoved += moved.Add;
            var pressed = 0;
            ((IQuickSlotView)window).Pressed += _ => pressed++;

            Assert.Equal("세트 1", ((TextBlock)window.SetNameButton.Content).Text);
            Assert.Equal((canMove, canMove), (window.PreviousSetButton.IsEnabled, window.NextSetButton.IsEnabled));
            Click(window.PreviousSetButton);
            Click(window.NextSetButton);
            Assert.Equal([-1, 1], moved);
            Raise(window.SetNameButton, Mouse.MouseDownEvent);
            Assert.Equal(0, pressed);
            Assert.All(FindAll<Button>(window), button => Assert.False(button.Focusable));
            window.Close();
        });
    }

    [Fact]
    public void 이름을_누르면_지금_세트가_보이게_목록을_펼치고_휠은_목록을_움직이며_고르면_접는다()
    {
        RunOnStaThread(() =>
        {
            var window = Open(20, active: 12);
            var (moved, picked) = (new List<int>(), new List<string>());
            window.SetMoved += moved.Add;
            window.SetPicked += picked.Add;
            Assert.Equal(Visibility.Collapsed, window.SetList.Visibility);

            Click(window.SetNameButton);
            window.UpdateLayout();
            Assert.Equal((true, Visibility.Visible), (window.IsListOpen, window.SetList.Visibility));
            Assert.Equal(11 * QuickSlotWindow.SetRowHeight, window.SetList.VerticalOffset);
            // 목록이 원 밖으로 나가면 그 부분의 입력이 원 바깥을 누른 것이 된다
            var corner = window.SetList.TranslatePoint(new Point(window.SetList.ActualWidth, window.SetList.ActualHeight), (UIElement)window.Content);
            Assert.True((corner - new Point(QuickSlotLayout.Center, QuickSlotLayout.Center)).Length < QuickSlotLayout.OuterRadius);

            Wheel(window, 120);
            window.UpdateLayout();
            Assert.Equal(10 * QuickSlotWindow.SetRowHeight, window.SetList.VerticalOffset);
            Assert.Empty(moved);

            Click(FindAll<Button>(window.SetList).Single(button => button.DataContext is QuickSlotSetRow { Name: "세트 5" }));
            Assert.Equal(["세트 5"], picked);
            Assert.False(window.IsListOpen);
            window.Close();
        });
    }

    [Fact]
    public void 목록_밖을_누르면_목록만_접고_누른_조각은_알리지_않으며_목록_안을_누르면_접지_않는다()
    {
        RunOnStaThread(() =>
        {
            var window = Open(setCount: 3);
            var pressed = new List<int?>();
            ((IQuickSlotView)window).Pressed += pressed.Add;
            Click(window.SetNameButton);
            window.UpdateLayout();

            Raise(FindAll<Button>(window.SetList).First(), Mouse.PreviewMouseDownEvent);
            Assert.True(window.IsListOpen);

            var piece = (UIElement)window.InputHitTest(new Point(QuickSlotLayout.Center, 20));
            var args = Raise(piece, Mouse.PreviewMouseDownEvent);
            Assert.Equal((false, true), (window.IsListOpen, args.Handled));
            Assert.Empty(pressed);

            Assert.False(Raise(piece, Mouse.PreviewMouseDownEvent).Handled);
            window.Close();
        });
    }

    [Fact]
    public void 끄는_그림은_이름이_있던_자리에서_출발해_움직인_만큼_옮겨지고_원래_이름은_흐려진다()
    {
        RunOnStaThread(() =>
        {
            var window = Open(setCount: 1);
            IQuickSlotView view = window;
            var root = (UIElement)window.Content;
            var scale = NativeMethods.GetWindowBounds(new WindowInteropHelper(window).Handle).Width / QuickSlotLayout.Size;
            Assert.Equal(Visibility.Collapsed, window.DragLabel.Visibility);
            var names = FindAll<TextBlock>(window.PieceList).Where(text => text.Text == "펜").ToArray();
            var name = Assert.Single(names);
            var before = name.TranslatePoint(default, root);

            view.ShowDrag(1, (0, 0));
            window.UpdateLayout();
            Assert.Equal(Visibility.Visible, window.DragLabel.Visibility);
            Assert.Equal(["1", "펜"], FindAll<TextBlock>(window.DragLabel).Select(text => text.Text));
            var dragged = FindAll<TextBlock>(window.DragLabel).Last();
            Assert.True((dragged.TranslatePoint(default, root) - before).Length < 0.5);
            Assert.Equal(0.3, ((StackPanel)name.Parent).Opacity);

            view.ShowDrag(1, (40, 30));
            window.UpdateLayout();
            Assert.True((dragged.TranslatePoint(default, root) - before - new Vector(40, 30) / scale).Length < 0.5);

            view.ShowDrag(null, default);
            Assert.Equal((Visibility.Collapsed, 1.0), (window.DragLabel.Visibility, ((StackPanel)name.Parent).Opacity));
            window.Close();
        });
    }

    [Fact]
    public void 끄는_그림은_아래의_입력을_막지_않는다()
    {
        RunOnStaThread(() =>
        {
            var window = Open(setCount: 1);
            ((IQuickSlotView)window).ShowDrag(1, (0, 0));
            window.UpdateLayout();

            var hit = (DependencyObject)window.InputHitTest(window.DragLabel.TranslatePoint(new Point(QuickSlotLayout.LabelWidth / 2, 10), window));
            Assert.True(window.PieceList.IsAncestorOf(hit));
            window.Close();
        });
    }

    private static QuickSlotWindow Open(int setCount, int active = 1)
    {
        var window = new QuickSlotWindow();
        var monitor = NativeMethods.GetMonitors().First(area => area.IsPrimary);
        ((IQuickSlotView)window).Open(Targets(), Sets(setCount, active), (monitor.Left + 600, monitor.Top + 500));
        return window;
    }

    private static QuickSlotSets Sets(int count, int active = 1) =>
        new([.. Enumerable.Range(1, count).Select(number => $"세트 {number}")], $"세트 {active}");

    private static void Click(Button button) => button.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));

    /// <returns>휠을 처리한 것으로 표시했는지.</returns>
    private static bool Wheel(QuickSlotWindow window, int delta)
    {
        var args = new MouseWheelEventArgs(Mouse.PrimaryDevice, 0, delta) { RoutedEvent = Mouse.PreviewMouseWheelEvent };
        window.PieceList.RaiseEvent(args);
        return args.Handled;
    }

    private static MouseButtonEventArgs Raise(UIElement target, RoutedEvent routed)
    {
        var args = new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = routed };
        target.RaiseEvent(args);
        return args;
    }

    private static IEnumerable<T> FindAll<T>(DependencyObject parent)
        where T : DependencyObject =>
        Enumerable.Range(0, VisualTreeHelper.GetChildrenCount(parent))
            .Select(index => VisualTreeHelper.GetChild(parent, index))
            .SelectMany(child => FindAll<T>(child).Concat(child is T found ? [found] : []));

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

            var circle = ((IQuickSlotView)window).Open(Targets(), Sets(3), ((monitor.Left + monitor.Right) / 2, (monitor.Top + monitor.Bottom) / 2));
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
        content.Show(Targets(), Sets(3));

        Assert.Equal(["펜", "비어 있음", "지운 붓"], content.Pieces.Take(3).Select(piece => piece.Label));
        Assert.Equal([true, false, false], content.Pieces.Take(3).Select(piece => piece.IsReady));

        content.Highlight(1);
        content.Highlight(3);
        Assert.Equal([3], content.Pieces.Where(piece => piece.IsHighlighted).Select(piece => piece.Number));
        content.Show(Targets(), Sets(3));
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

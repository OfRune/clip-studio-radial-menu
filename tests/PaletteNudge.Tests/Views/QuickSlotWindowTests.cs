using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using PaletteNudge.QuickSlot;
using PaletteNudge.Relay;
using PaletteNudge.Theming;
using PaletteNudge.Views;

namespace PaletteNudge.Tests.Views;

/// <summary>원형 퀵슬롯 창(ui-ux FR-037, FR-039, FR-050, FR-051, FR-054).</summary>
public class QuickSlotWindowTests
{
    [Fact]
    public void 활성_창이_되지_않는_창으로_화면_안에_열고_원_안만_입력을_받으며_닫았다_다시_열_수_있다()
    {
        RunOnStaThread(() =>
        {
            var window = CreateWindow();
            IQuickSlotView view = window;
            var monitor = NativeMethods.GetMonitors().First(area => area.IsPrimary);

            var circle = view.Open(Targets(), Sets(3), (monitor.Left + 1, monitor.Top + 1));

            var handle = new WindowInteropHelper(window).Handle;
            var (x, y, width, _) = NativeMethods.GetWindowBounds(handle);
            Assert.Equal((monitor.Left, monitor.Top), (x, y));
            Assert.Equal((x + width / 2.0, y + width / 2.0), (circle.CenterX, circle.CenterY));
            Assert.Equal((true, false, true), (NativeMethods.IsNoActivate(handle), window.IsActive, window.IsVisible));

            Assert.NotNull(window.InputHitTest(new Point(QuickSlotLayout.Center, QuickSlotLayout.Center)));
            Assert.NotNull(window.InputHitTest(new Point(QuickSlotLayout.Center, 20)));
            Assert.Null(window.InputHitTest(new Point(8, 8)));
            Assert.NotNull(window.InputHitTest(new Point(QuickSlotLayout.Center, QuickSlotLayout.SetRowTop + 5)));
            Assert.Null(window.InputHitTest(new Point(QuickSlotLayout.Center, QuickSlotLayout.SetRowTop - 5)));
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
            var window = CreateWindow();
            IQuickSlotView view = window;
            var monitor = NativeMethods.GetMonitors().First(area => area.IsPrimary);
            view.Open(Targets(), Sets(3), (monitor.Left + 600, monitor.Top + 500));
            var got = new List<string>();
            view.Pressed += number => got.Add($"누름 {number}");
            view.Released += () => got.Add("뗌");

            Raise(window, new Point(QuickSlotLayout.Center, 20), Mouse.MouseDownEvent);
            Raise(window, new Point(QuickSlotLayout.Center, QuickSlotLayout.Size - 20), Mouse.MouseUpEvent);
            Raise(window, new Point(QuickSlotLayout.Center, QuickSlotLayout.Center + 46), Mouse.MouseDownEvent);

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
            Assert.Equal(11 * QuickSlotLayout.SetRowHeight, window.SetList.VerticalOffset);
            // 목록이 원 밖으로 나가면 그 부분의 입력이 원 바깥을 누른 것이 된다
            var corner = window.SetList.TranslatePoint(new Point(window.SetList.ActualWidth, window.SetList.ActualHeight), (UIElement)window.Content);
            Assert.True((corner - new Point(QuickSlotLayout.Center, QuickSlotLayout.Center)).Length < QuickSlotLayout.OuterRadius);

            Wheel(window, 120);
            window.UpdateLayout();
            Assert.Equal(10 * QuickSlotLayout.SetRowHeight, window.SetList.VerticalOffset);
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
            Assert.Equal(0.3, ((StackPanel)((FitText)name.Parent).Parent).Opacity);

            view.ShowDrag(1, (40, 30));
            window.UpdateLayout();
            Assert.True((dragged.TranslatePoint(default, root) - before - new Vector(40, 30) / scale).Length < 0.5);

            view.ShowDrag(null, default);
            Assert.Equal((Visibility.Collapsed, 1.0), (window.DragLabel.Visibility, ((StackPanel)((FitText)name.Parent).Parent).Opacity));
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

    [Fact]
    public void 사각형은_고른_색을_화면에_그대로_그리고_끝_색까지_고를_수_있다()
    {
        RunOnStaThread(() =>
        {
            var window = Open(setCount: 1);
            var colors = window.Colors;
            foreach (var degrees in new[] { 0.0, 45, 130, 213, 359 })
            {
                var onRing = ColorPalette.RingPointAt(degrees);
                Pick(colors, colors.Hue, onRing);
                AssertPainted(window, colors.Hue, onRing, ColorPalette.HueAt(degrees), colors.HueMark);
                foreach (var at in new[] { new Point(1, 1), new Point(73, 1), new Point(30, 40), new Point(1, 73), new Point(60, 70) })
                {
                    Pick(colors, colors.Shade, at);
                    AssertPainted(window, colors.Shade, at, colors.SelectedColor, colors.ShadeMark);
                }
            }

            Pick(colors, colors.Shade, new Point(-50, -50));
            Assert.Equal(System.Windows.Media.Colors.White, colors.SelectedColor);
            Pick(colors, colors.Shade, new Point(30, 500));
            Assert.Equal(System.Windows.Media.Colors.Black, colors.SelectedColor);
            window.Close();
        });
    }

    [Fact]
    public void 고리는_커서가_벗어나도_가운데에서_이은_방향의_색상을_고르고_떼면_제자리에_있는_사각형의_표시_자리를_알린다()
    {
        RunOnStaThread(() =>
        {
            var window = Open(setCount: 1);
            var colors = window.Colors;
            var picked = new List<(int X, int Y)>();
            ((IQuickSlotView)window).ColorPicked += picked.Add;
            Pick(colors, colors.Shade, new Point(73, 1));
            picked.Clear();
            const double c = ColorPalette.Center;

            colors.Press(colors.Hue, new Point(c, c - 65));
            Assert.Equal(Color.FromRgb(255, 0, 0), colors.SelectedColor);
            foreach (var distance in new[] { 10, 65, 1000 })
            {
                colors.Move(new Point(c, c + distance));
                Assert.Equal(Color.FromRgb(0, 255, 255), colors.SelectedColor);
                Assert.Equal(c + 65.5, Canvas.GetTop(colors.HueMark) + colors.HueMark.Height / 2);
            }

            Assert.Equal((73.0, 1.0), (Canvas.GetLeft(colors.ShadeMark) + colors.ShadeMark.Width / 2, Canvas.GetTop(colors.ShadeMark) + colors.ShadeMark.Height / 2));
            colors.Release();
            var at = colors.Shade.PointToScreen(new Point(73, 1));
            Assert.Equal([((int)at.X, (int)at.Y)], picked);
            window.Close();
        });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void 누르고_있는_동안에만_고르는_색을_표시_위쪽에_크게_보이고_떼기를_알리기_전에_지운다(bool isRing)
    {
        RunOnStaThread(() =>
        {
            var window = Open(setCount: 1);
            var colors = window.Colors;
            Pick(colors, colors.Shade, new Point(50, 20));
            Assert.Equal(Visibility.Hidden, colors.Bubble.Visibility);
            var atPick = new List<Visibility>();
            ((IQuickSlotView)window).ColorPicked += _ => atPick.Add(colors.Bubble.Visibility);

            colors.Press(isRing ? colors.Hue : colors.Shade, isRing ? ColorPalette.RingPointAt(100) : new Point(60, 10));
            var before = colors.SelectedColor;
            colors.Move(isRing ? ColorPalette.RingPointAt(200) : new Point(10, 500));
            Assert.NotEqual(before, colors.SelectedColor);
            Assert.Equal((Visibility.Visible, colors.SelectedColor), (colors.Bubble.Visibility, ((SolidColorBrush)colors.BubbleColor.Fill).Color));
            window.UpdateLayout();
            var mark = colors.ShadeMark.TranslatePoint(new Point(4.5, 4.5), colors);
            Assert.Equal(new Vector(0, 40), mark - colors.Bubble.TranslatePoint(new Point(25, 25), colors));
            var under = (DependencyObject)window.InputHitTest(colors.Bubble.TranslatePoint(new Point(25, 25), window));
            Assert.False(under is not null && colors.Bubble.IsAncestorOf(under));

            colors.Release();
            Assert.Equal([Visibility.Hidden], atPick);

            // 떼기 전에 누름이 끊겨도 지운다
            colors.Press(colors.Shade, new Point(10, 10));
            colors.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, 0) { RoutedEvent = Mouse.LostMouseCaptureEvent });
            Assert.Equal((Visibility.Hidden, 1), (colors.Bubble.Visibility, atPick.Count));
            window.Close();
        });
    }

    [Theory]
    [InlineData(0, "사각형")]
    [InlineData(36, "사각형")]
    [InlineData(46, "")]
    [InlineData(56, "고리")]
    [InlineData(65, "고리")]
    [InlineData(78, "고리")]
    public void 고리_안팎의_빈_곳을_눌러도_고리를_잡는다(double distance, string expected)
    {
        RunOnStaThread(() =>
        {
            var window = Open(setCount: 1);
            var hit = (DependencyObject)window.InputHitTest(new Point(QuickSlotLayout.Center + distance, QuickSlotLayout.Center));

            Assert.Equal(expected, window.Colors.Shade.IsAncestorOf(hit) ? "사각형" : window.Colors.Hue.IsAncestorOf(hit) ? "고리" : "");
            window.Close();
        });
    }

    [Fact]
    public void 사각형에서_끄는_동안에는_표시만_옮기고_떼면_그_자리의_화면_좌표를_알리며_조각을_누른_것으로_보지_않는다()
    {
        RunOnStaThread(() =>
        {
            var window = Open(setCount: 1);
            IQuickSlotView view = window;
            var got = new List<string>();
            view.Pressed += _ => got.Add("조각");
            view.ColorPressed += () => got.Add("누름");
            view.ColorPicked += point => got.Add($"{point}");
            view.ShowColorProblem("이유");
            Assert.Equal(Visibility.Visible, window.ColorProblem.Visibility);

            Assert.True(Raise(window.Colors.ShadeHue, Mouse.MouseDownEvent).Handled);
            window.Colors.Release();
            got.Clear();

            window.Colors.Press(window.Colors.Shade, new Point(10, 10));
            Assert.Equal(Visibility.Collapsed, window.ColorProblem.Visibility);
            var before = window.Colors.SelectedColor;
            window.Colors.Move(new Point(40, 50));
            Assert.NotEqual(before, window.Colors.SelectedColor);
            Assert.Equal(["누름"], got);

            window.Colors.Release();
            var at = window.Colors.Shade.PointToScreen(new Point(40, 50));
            Assert.Equal(["누름", $"{((int)at.X, (int)at.Y)}"], got);

            // CSP가 색을 가져가는 동안에는 표시를 지우고, 앱이 보낸 클릭을 받지 않는다
            view.SetColorReady(false);
            Assert.Equal(Visibility.Hidden, window.Colors.ShadeMark.Visibility);
            Assert.True(Raise(window.Colors.ShadeHue, Mouse.MouseDownEvent).Handled);
            Assert.Equal(2, got.Count);
            view.SetColorReady(true);
            Assert.Equal(Visibility.Visible, window.Colors.ShadeMark.Visibility);
            window.Close();
        });
    }

    [Fact]
    public void 세트_줄은_커서_판정과_같은_자리에_있고_색_영역은_원의_가운데에_있다()
    {
        RunOnStaThread(() =>
        {
            var window = Open(setCount: 1);
            var root = (UIElement)window.Content;
            var row = window.SetRowPanel;
            Assert.Equal(new Point(QuickSlotLayout.Center - QuickSlotLayout.SetRowWidth / 2, QuickSlotLayout.SetRowTop), row.TranslatePoint(default, root));
            Assert.Equal((QuickSlotLayout.SetRowWidth, QuickSlotLayout.SetRowHeight), (row.ActualWidth, row.ActualHeight));
            Assert.Equal(row.ActualWidth, row.Children.Cast<FrameworkElement>().Sum(button => button.ActualWidth + button.Margin.Left + button.Margin.Right));
            Assert.Equal(
                new Point(QuickSlotLayout.Center, QuickSlotLayout.Center),
                window.Colors.Shade.TranslatePoint(new Point(ColorPalette.Side / 2, ColorPalette.Side / 2), root));
            window.Close();
        });
    }

    private static void Pick(ColorArea colors, Grid part, Point at)
    {
        colors.Press(part, at);
        colors.Release();
    }

    /// <summary>위치 표시를 지운 화면의 픽셀이 그 색과 같은지 본다.</summary>
    private static void AssertPainted(QuickSlotWindow window, UIElement part, Point at, Color expected, UIElement mark)
    {
        mark.Visibility = Visibility.Hidden;
        window.UpdateLayout();
        var bitmap = new RenderTargetBitmap((int)QuickSlotLayout.Size, (int)QuickSlotLayout.Size, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render((Visual)window.Content);
        mark.Visibility = Visibility.Visible;
        var point = part.TranslatePoint(at, (UIElement)window.Content);
        var pixel = new byte[4];
        bitmap.CopyPixels(new Int32Rect((int)point.X, (int)point.Y, 1, 1), pixel, 4, 0);
        Assert.Equal(255, pixel[3]);
        // 픽셀 가운데와 누른 자리가 반 픽셀 다르다
        Assert.InRange(pixel[2] - expected.R, -12, 12);
        Assert.InRange(pixel[1] - expected.G, -12, 12);
        Assert.InRange(pixel[0] - expected.B, -12, 12);
    }

    private static QuickSlotWindow Open(int setCount, int active = 1)
    {
        var window = CreateWindow();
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
            var window = CreateWindow();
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

    [Theory]
    [InlineData(80)]
    [InlineData(150)]
    public void 크기를_바꾸면_원과_누르는_영역이_같은_비율로_바뀐다(int percent)
    {
        RunOnStaThread(() =>
        {
            var window = CreateWindow();
            IQuickSlotView view = window;
            var monitor = NativeMethods.GetMonitors().First(area => area.IsPrimary);
            var cursor = ((monitor.Left + monitor.Right) / 2, (monitor.Top + monitor.Bottom) / 2);
            var normal = view.Open(Targets(), Sets(3), cursor);
            view.Hide();

            window.Percent = percent;
            var circle = view.Open(Targets(), Sets(3), cursor);

            // 작은 모니터에서는 들어가는 만큼만 커진다
            var (_, _, width, height) = NativeMethods.GetWindowBounds(new WindowInteropHelper(window).Handle);
            Assert.InRange(width, 1, monitor.Right - monitor.Left);
            Assert.InRange(height, 1, monitor.Bottom - monitor.Top + 1);
            var scale = circle.OuterRadius / normal.OuterRadius;
            Assert.True(percent < 100 ? Math.Abs(scale - 0.8) < 0.01 : scale is > 1 and < 1.51);
            Assert.Equal(scale, circle.InnerRadius / normal.InnerRadius, 6);

            // 화면 배율과 관계없이 그린 자리와 누르는 자리가 맞는다
            Assert.NotNull(window.InputHitTest(new Point(window.Width / 2, 20 * scale)));
            Assert.NotNull(window.InputHitTest(new Point(window.Width / 2, (QuickSlotLayout.SetRowTop + 5) * scale)));
            Assert.Null(window.InputHitTest(new Point(8 * scale, 8 * scale)));

            window.Percent = 100;
            view.Hide();
            Assert.Equal(normal.OuterRadius, view.Open(Targets(), Sets(3), cursor).OuterRadius);
            window.Close();
        });
    }

    /// <summary>색은 앱의 리소스에 있으므로, 앱이 없는 시험에서는 창에 직접 넣는다. 색이 없는 조각은 입력을 받지 않는다.</summary>
    private static QuickSlotWindow CreateWindow()
    {
        var window = new QuickSlotWindow();
        ThemeResources.Apply(window.Resources, Theme.Gray);
        return window;
    }
}

using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using PaletteNudge.Assign;
using PaletteNudge.Tests.Assign;
using PaletteNudge.Views;

namespace PaletteNudge.Tests.Views;

/// <summary>슬롯 할당 화면의 누르기와 키보드(ui-ux FR-042, FR-047).</summary>
public class SlotAssignViewTests
{
    [Fact]
    public void 줄을_누르고_떼면_연결하고_다른_줄에서_떼거나_두_번째_누름이면_연결하지_않는다() => Run((screen, view) =>
    {
        Press(view, "G펜", clicks: 1);
        Release(view, "둥근 펜");
        Assert.Null(screen.Slots.Slots[0].Link);

        Press(view, "G펜", clicks: 1);
        Release(view, "G펜");
        Press(view, "G펜", clicks: 2);
        Release(view, "G펜");

        Assert.Equal(["G펜", "비어 있음"], screen.Slots.Slots.Take(2).Select(slot => slot.ListName));
        Assert.Equal((1, "슬롯 2"), (view.SlotList.SelectedIndex, view.SlotTitle.Text));
    });

    [Fact]
    public void 줄을_고르기만_하면_연결하지_않고_Enter로_연결하며_목록이_바뀌어도_고른_줄이_남는다() => Run((screen, view) =>
    {
        view.ItemList.SelectedItem = screen.Row("저장");
        Idle();
        Assert.Null(screen.Slots.Slots[0].Link);

        Key_(view, Key.Enter);
        Assert.Equal("저장", screen.Slots.Slots[0].ListName);

        screen.Items.SearchText = "저장";
        Idle();
        Assert.Equal("저장", ((ItemRow)view.ItemList.SelectedItem).Name);
    });

    [Fact]
    public void 칸을_고르면_세부_영역이_그_칸을_보이고_연결을_지운다() => Run((screen, view) =>
    {
        screen.Assign.Assign(screen.Row("G펜"));
        view.SlotList.SelectedIndex = 0;
        Idle();
        Assert.Equal(("슬롯 1", "G펜", true), (view.SlotTitle.Text, view.LabelBox.Text, view.UnlinkButton.IsEnabled));

        view.UnlinkButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Idle();

        Assert.Null(screen.Slots.Slots[0].Link);
        Assert.Equal((0, false), (view.SlotList.SelectedIndex, view.UnlinkButton.IsEnabled));
    });

    [Fact]
    public void 칸_8개와_세부_영역이_설정_창_높이에_모두_들어간다() => Run((_, view) =>
    {
        var last = (ListBoxItem)view.SlotList.ItemContainerGenerator.ContainerFromIndex(7);
        var bottom = last.TranslatePoint(new Point(0, last.ActualHeight), view.SlotList).Y;

        Assert.True(bottom <= view.SlotList.ActualHeight + 1, $"8번 칸 {bottom}, 목록 {view.SlotList.ActualHeight}");
        Assert.True(view.UnlinkButton.TranslatePoint(new Point(view.UnlinkButton.ActualWidth, 0), view).X <= view.ActualWidth);
        Assert.True(view.ItemList.ActualHeight > 200, $"항목 목록 {view.ItemList.ActualHeight}");
    });

    private static void Press(SlotAssignView view, string name, int clicks) => Raise(view, name, UIElement.PreviewMouseLeftButtonDownEvent, clicks);

    private static void Release(SlotAssignView view, string name) => Raise(view, name, UIElement.MouseLeftButtonUpEvent, clicks: 1);

    private static void Raise(SlotAssignView view, string name, RoutedEvent routed, int clicks)
    {
        var row = view.ItemList.Items.Cast<ItemRow>().First(row => row.Name == name && !row.IsHeader);
        view.ItemList.ScrollIntoView(row);
        Idle();
        var source = Find<TextBlock>(view.ItemList.ItemContainerGenerator.ContainerFromItem(row), "NameText")!;
        var e = new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = routed, Source = source };
        typeof(MouseButtonEventArgs).GetProperty(nameof(e.ClickCount))!.SetValue(e, clicks);
        // 이 두 이벤트는 요소마다 따로 일어나므로 목록에 직접 보내고, 누른 줄은 Source로 알린다
        view.ItemList.RaiseEvent(e);
        Idle();
    }

    private static void Key_(SlotAssignView view, Key key)
    {
        view.ItemList.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(view), 0, key) { RoutedEvent = Keyboard.KeyDownEvent });
        Idle();
    }

    private static T? Find<T>(DependencyObject node, string name)
        where T : FrameworkElement
    {
        if (node is T found && found.Name == name)
        {
            return found;
        }

        return Enumerable.Range(0, VisualTreeHelper.GetChildrenCount(node))
            .Select(index => Find<T>(VisualTreeHelper.GetChild(node, index), name))
            .FirstOrDefault(child => child is not null);
    }

    private static void Idle() => Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);

    // WPF 창은 STA 스레드에서만 만들 수 있다
    private static void Run(Action<AssignFixture, SlotAssignView> action)
    {
        Exception? error = null;
        var thread = new Thread(() => error = Record.Exception(() =>
        {
            using var screen = new AssignFixture();
            screen.ReadTools();
            var view = new SlotAssignView { DataContext = screen.Assign };
            var window = new Window { Content = view, Width = 850, Height = 590, ShowActivated = false };
            window.Show();
            Idle();
            action(screen, view);
            window.Close();
        }));
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (error is not null)
        {
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Throw(error);
        }
    }
}

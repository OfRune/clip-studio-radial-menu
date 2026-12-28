using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using PaletteNudge.Assign;
using PaletteNudge.QuickSlot;
using PaletteNudge.Slots;
using PaletteNudge.Tests.Assign;
using PaletteNudge.Theming;
using PaletteNudge.Views;

namespace PaletteNudge.Tests.Views;

/// <summary>슬롯 할당 화면의 누르기와 키보드(ui-ux FR-042, FR-047, FR-058).</summary>
[Collection(WpfCollection.Name)]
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
    public void 바로_실행_키로_바꾸면_원_대신_여덟_줄이_모두_보이고_고른_줄에_키와_연결을_지정한다() => Run((screen, view) =>
    {
        Click(view.DirectTab);
        Assert.True(screen.Assign.IsDirect);
        Assert.Equal((false, true, "바로 실행 키 1"), (view.SlotList.IsVisible, view.DirectList.IsVisible, view.SlotTitle.Text));
        var last = (ListBoxItem)view.DirectList.ItemContainerGenerator.ContainerFromIndex(7);
        Assert.True(last.TranslatePoint(new Point(0, last.ActualHeight), view.DirectList).Y <= view.DirectList.ActualHeight + 1);
        Assert.DoesNotContain(view.ItemList.Items.Cast<ItemRow>(), row =>
            Find<Button>(view.ItemList.ItemContainerGenerator.ContainerFromItem(row), "FillButton")!.IsEnabled);

        // 줄 안의 키 버튼에 초점이 가면 그 줄이 골라진다
        var button = Find<Button>(view.DirectList.ItemContainerGenerator.ContainerFromIndex(4), "KeyButton")!;
        button.RaiseEvent(new KeyboardFocusChangedEventArgs(Keyboard.PrimaryDevice, 0, null, button) { RoutedEvent = Keyboard.GotKeyboardFocusEvent });
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        screen.Slots.DirectKeys[4].Key.HandleKey(Key.F5, hasModifier: false, isRepeat: false);
        Press(view, "G펜", clicks: 1);
        Release(view, "G펜");

        Assert.Equal((4, "F5", "바로 실행 키 5"), (view.DirectList.SelectedIndex, button.Content, view.SlotTitle.Text));
        Assert.Equal((5, "G펜"), (Assert.Single(screen.Slots.DirectKeysToSettings()).No, screen.Slots.DirectKeys[4].ListName));

        Click(view.CircleTab);
        Assert.False(screen.Assign.IsDirect);
        Assert.Equal((true, false, "슬롯 1", "비어 있음"), (view.SlotList.IsVisible, view.DirectList.IsVisible, view.SlotTitle.Text, screen.Names.First()));
        Click(view.DirectTab);
        Assert.Equal((true, "바로 실행 키 5"), (view.DirectList.IsVisible, view.SlotTitle.Text));

        // 사용자가 누른 것과 같은 길로 고른다. IsChecked에 바로 넣으면 바인딩이 풀린다
        static void Click(RadioButton tab)
        {
            ((ISelectionItemProvider)new RadioButtonAutomationPeer(tab)).Select();
            Idle();
        }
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

    [Fact]
    public void 조각_8개는_1번이_위이고_시계_방향으로_겹치지_않으며_누른_자리의_조각이_골라진다() => Run((screen, view) =>
    {
        var center = QuickSlotLayout.Size / 2;
        // 조각마다 가운데와 양쪽 끝 가까이를 누른다
        foreach (var number in Enumerable.Range(1, 8))
        {
            foreach (var offset in new[] { -18, 0, 18 })
            {
                screen.Assign.SelectedSlot = screen.Slots.Slots[number % 8];
                Idle();
                var angle = (((number - 1) * 45) + offset) * Math.PI / 180;
                var radius = QuickSlotLayout.Size * 0.36;
                var hit = (UIElement)view.SlotList.InputHitTest(new Point(center + (radius * Math.Sin(angle)), center - (radius * Math.Cos(angle))));

                hit.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = Mouse.MouseDownEvent });
                Idle();

                Assert.Equal((number, offset, number), (number, offset, screen.Assign.SelectedSlot.Number));
            }
        }

        Assert.Null(view.SlotList.InputHitTest(new Point(center, center)));
    });

    [Fact]
    public void 화면에_그린_조각끼리_겹치는_넓이가_없고_모두_원_안에_있다() => Run((_, view) =>
    {
        var shapes = Enumerable.Range(0, 8).Select(index =>
        {
            var path = Find<Path>(view.SlotList.ItemContainerGenerator.ContainerFromIndex(index), "Shape")!;
            return new CombinedGeometry(path.RenderedGeometry, null) { Transform = (Transform)path.TransformToAncestor(view.SlotList) };
        }).ToList();
        var circle = new Rect(0, 0, QuickSlotLayout.Size, QuickSlotLayout.Size);

        Assert.All(shapes, shape => Assert.True(shape.GetArea() > 1000 && circle.Contains(shape.Bounds), $"{shape.GetArea()} {shape.Bounds}"));
        foreach (var first in Enumerable.Range(0, 8))
        {
            foreach (var second in Enumerable.Range(first + 1, 7 - first))
            {
                var overlap = Geometry.Combine(shapes[first], shapes[second], GeometryCombineMode.Intersect, null).GetArea();
                Assert.True(overlap < 1, $"{first + 1}번과 {second + 1}번이 {overlap}만큼 겹침");
            }
        }
    });

    [Fact]
    public void 조각마다_번호와_연결_이름을_읽는_이름이_있다() => Run((screen, view) =>
    {
        screen.Assign.Assign(screen.Row("G펜"));
        Idle();

        Assert.StartsWith("슬롯 1, G펜", AutomationProperties.GetName(view.SlotList.ItemContainerGenerator.ContainerFromIndex(0)));
        Assert.StartsWith("슬롯 8, 비어 있음", AutomationProperties.GetName(view.SlotList.ItemContainerGenerator.ContainerFromIndex(7)));
    });

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void 표시_이름을_적고_저장이나_Enter를_누르면_저장하고_알린다(bool useButton) => Run((screen, view) =>
    {
        screen.Assign.Assign(screen.Row("G펜"));
        screen.Assign.SelectedSlot = screen.Slots.Slots[0];
        Idle();
        var saved = 0;
        screen.Slots.Changed += (_, _) => saved++;

        view.LabelBox.Text = "선 따기";
        if (useButton)
        {
            view.SaveLabelButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }
        else
        {
            view.LabelBox.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(view), 0, Key.Enter) { RoutedEvent = Keyboard.KeyDownEvent });
        }

        Idle();

        Assert.Equal(("선 따기", 1), (screen.Slots.Slots[0].ListName, saved));
        Assert.Equal("슬롯 1의 표시 이름을 \"선 따기\"(으)로 저장했습니다", screen.Assign.MessageText);
    });

    [Theory]
    [InlineData("진한 부드러운 수채 붓 연습용 1")]
    [InlineData("가나다라마바사아자차카타파하가나다라마바")]
    [InlineData("Watercolor brush no2")]
    public void 가장_긴_이름도_조각에서_잘리지_않는다(string name) => Run((screen, view) =>
    {
        screen.Assign.Assign(screen.Row("G펜"));
        screen.Slots.Slots[0].Label = name;
        Idle();
        var text = Find<TextBlock>(view.SlotList.ItemContainerGenerator.ContainerFromIndex(0), "NameText")!;
        var shown = text.ActualHeight;

        text.Measure(new Size(QuickSlotLayout.LabelWidth, double.PositiveInfinity));

        Assert.True(name.Length <= 20 && text.DesiredSize.Height <= shown + 0.5 && shown <= 38, $"{text.FontSize}: {text.DesiredSize.Height}, 보이는 높이 {shown}");
    });

    [Fact]
    public void 쓸_수_없는_조각만_구석에_표시가_있고_올리면_이유가_보이며_이름과_겹치지_않는다() => Run((screen, view) =>
    {
        foreach (var slot in screen.Slots.Slots)
        {
            slot.SetLink(SlotLink.Create("G", "진한 부드러운 수채 붓 연습용 1"), null, "쓸 수 없는 이유", notice: "알아 둘 내용");
        }

        screen.Slots.Slots[1].SetLink(SlotLink.Create("G", "G펜"), null, "", notice: "알아 둘 내용");
        Idle();

        Assert.Equal(["!", "", "!"], screen.Slots.Slots.Take(3).Select(slot => slot.MarkText));
        Assert.Equal("쓸 수 없는 이유\n알아 둘 내용", MarkOf(2).ToolTip);
        Assert.False(MarkOf(1).IsVisible);
        foreach (var index in Enumerable.Range(0, 8).Where(index => index != 1))
        {
            var name = Find<TextBlock>(view.SlotList.ItemContainerGenerator.ContainerFromIndex(index), "NameText")!;
            Assert.True(MarkOf(index).IsVisible);
            Assert.False(BoundsOf(MarkOf(index)).IntersectsWith(BoundsOf(name)), $"{index + 1}번: {BoundsOf(MarkOf(index))}, {BoundsOf(name)}");
        }

        Border MarkOf(int index) => Find<Border>(view.SlotList.ItemContainerGenerator.ContainerFromIndex(index), "Mark")!;
        Rect BoundsOf(FrameworkElement element) => element.TransformToAncestor(view.SlotList).TransformBounds(new Rect(element.RenderSize));
    });

    [Fact]
    public void 방향키로_옆_조각을_고르고_끝에서는_이어진다() => Run((screen, view) =>
    {
        int[] picked = [.. new[] { Key.Left, Key.Right, Key.Down, Key.Up, Key.End, Key.Home }.Select(key =>
        {
            view.SlotList.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(view), 0, key) { RoutedEvent = Keyboard.PreviewKeyDownEvent });
            return screen.Assign.SelectedSlot.Number;
        })];

        Assert.Equal([8, 1, 2, 1, 8, 1], picked);
    });

    [Fact]
    public void 연결해도_항목_목록의_자리가_움직이지_않는다() => Run((screen, view) =>
    {
        var before = view.ItemList.TranslatePoint(default, view).Y;

        screen.Assign.Assign(screen.Row("G펜"));
        Idle();

        Assert.NotEqual("", screen.Assign.MessageText);
        Assert.Equal(before, view.ItemList.TranslatePoint(default, view).Y);
    });

    [Fact]
    public void 항목이나_칸을_끌어_칸에_놓으면_연결하거나_맞바꾸고_놓을_칸을_표시한다() => Run((screen, view) =>
    {
        var third = (ListBoxItem)view.SlotList.ItemContainerGenerator.ContainerFromIndex(2);

        var over = Drag(third, DragDrop.DragOverEvent, screen.Row("G펜"));
        Assert.Equal((DragDropEffects.Copy, "drop"), (over.Effects, third.Tag));
        Drag(third, DragDrop.DropEvent, screen.Row("G펜"));
        Assert.Equal(("G펜", 2, null), (screen.Slots.Slots[2].ListName, view.SlotList.SelectedIndex, third.Tag));

        var first = (ListBoxItem)view.SlotList.ItemContainerGenerator.ContainerFromIndex(0);
        Drag(first, DragDrop.DropEvent, screen.Slots.Slots[2]);
        Assert.Equal(["G펜", "비어 있음", "비어 있음"], screen.Names.Take(3));

        // 다른 앱에서 끌어 온 글자는 받지 않는다
        Assert.Equal(DragDropEffects.None, Drag(first, DragDrop.DragOverEvent, "글자").Effects);
        Drag(first, DragDrop.DropEvent, "글자");
        Assert.Equal("G펜", screen.Slots.Slots[0].ListName);
    });

    [Fact]
    public void 그룹_줄에만_그룹째_넣기가_있고_누르면_그룹_줄은_연결하지_않는다() => Run((screen, view) =>
    {
        var buttons = view.ItemList.Items.Cast<ItemRow>()
            .Where(row => Find<Button>(view.ItemList.ItemContainerGenerator.ContainerFromItem(row), "FillButton")!.IsVisible)
            .Select(row => row.Name);
        Assert.Equal(["펜", "마커"], buttons);

        var group = view.ItemList.Items.Cast<ItemRow>().First(row => row.IsGroup);
        var button = Find<Button>(view.ItemList.ItemContainerGenerator.ContainerFromItem(group), "FillButton")!;
        Raise(view, button, UIElement.PreviewMouseLeftButtonDownEvent, clicks: 1);
        Raise(view, button, UIElement.MouseLeftButtonUpEvent, clicks: 1);
        Assert.Null(screen.Slots.Slots[0].Link);
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

        Assert.Equal(["G펜", "둥근 펜", "비어 있음"], screen.Names.Take(3));
    });

    private static DragEventArgs Drag(ListBoxItem target, RoutedEvent routed, object data)
    {
        // DragEventArgs는 WPF 안에서만 만들 수 있다
        var e = (DragEventArgs)typeof(DragEventArgs)
            .GetConstructors(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)[0]
            .Invoke([new DataObject(data.GetType(), data), DragDropKeyStates.LeftMouseButton, DragDropEffects.Copy | DragDropEffects.Move, target, default(Point)]);
        e.RoutedEvent = routed;
        target.RaiseEvent(e);
        Idle();
        return e;
    }

    private static void Press(SlotAssignView view, string name, int clicks) => Raise(view, name, UIElement.PreviewMouseLeftButtonDownEvent, clicks);

    private static void Release(SlotAssignView view, string name) => Raise(view, name, UIElement.MouseLeftButtonUpEvent, clicks: 1);

    private static void Raise(SlotAssignView view, string name, RoutedEvent routed, int clicks)
    {
        var row = view.ItemList.Items.Cast<ItemRow>().First(row => row.Name == name && !row.IsHeader);
        view.ItemList.ScrollIntoView(row);
        Idle();
        Raise(view, Find<TextBlock>(view.ItemList.ItemContainerGenerator.ContainerFromItem(row), "NameText")!, routed, clicks);
    }

    private static void Raise(SlotAssignView view, FrameworkElement source, RoutedEvent routed, int clicks)
    {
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
            // 조각의 색은 앱 자원에 있다. 색이 없으면 조각이 눌리지 않는다
            ThemeResources.Apply(window.Resources, Theme.Gray);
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

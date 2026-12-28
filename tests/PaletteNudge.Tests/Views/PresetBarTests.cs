using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using PaletteNudge.Logging;
using PaletteNudge.Presets;
using PaletteNudge.Settings;
using PaletteNudge.Slots;
using PaletteNudge.Views;

namespace PaletteNudge.Tests.Views;

/// <summary>슬롯 영역 위쪽의 세트 줄(preset FR-011~013).</summary>
[Collection(WpfCollection.Name)]
public class PresetBarTests
{
    [Fact]
    public void 새_세트가_골라지고_목록이나_버튼으로_전환하며_밖에서_바꾸거나_지워도_지금_세트가_보인다() => Run(["A"], (presets, bar) =>
    {
        Assert.Equal((false, false, false, true), (bar.PreviousButton.IsEnabled, bar.NextButton.IsEnabled, bar.DeleteButton.IsEnabled, bar.AddButton.IsEnabled));
        Assert.Equal(("세트가 하나뿐이면 삭제할 수 없습니다", false), (bar.StatusLine.Text, bar.UndoButton.IsEnabled));

        Click(bar.AddButton);
        Assert.Equal((1, "세트 1", true, true), (bar.List.SelectedIndex, presets.CurrentName, bar.PreviousButton.IsEnabled, bar.DeleteButton.IsEnabled));
        Click(bar.NextButton);
        Assert.Equal((0, "A"), (bar.List.SelectedIndex, presets.CurrentName));
        Click(bar.PreviousButton);
        Assert.Equal((1, "세트 1"), (bar.List.SelectedIndex, presets.CurrentName));
        bar.List.SelectedIndex = 0;
        Idle();
        Assert.Equal("A", presets.CurrentName);

        // 원의 빈 조각을 눌렀을 때처럼 이 화면 밖에서 전환해도 따라간다
        presets.Apply("세트 1");
        Idle();
        Assert.Equal(1, bar.List.SelectedIndex);
        Click(bar.DeleteButton);
        Assert.Equal("A", Assert.Single(presets.Saved).Name);
        Assert.Same(presets.Current, bar.List.SelectedItem);
    });

    [Fact]
    public void 세트가_20개면_새_세트를_누를_수_없고_이유를_보인다() => Run([.. Enumerable.Range(1, 20).Select(number => $"{number}")], (_, bar) =>
    {
        Assert.False(bar.AddButton.IsEnabled);
        Assert.Equal("세트는 20개까지 만들 수 있습니다. 쓰지 않는 세트를 삭제해 주세요", bar.StatusLine.Text);
    });

    [Fact]
    public void 이름_변경을_누르면_입력칸이_열리고_Enter로_바꾸고_Esc로_취소한다() => Run(["A", "B"], (presets, bar) =>
    {
        Assert.False(bar.NameBox.IsVisible);

        Click(bar.RenameButton);
        Assert.Equal((true, false, "A", "A"), (bar.NameBox.IsVisible, bar.List.IsVisible, bar.NameBox.Text, bar.NameBox.SelectedText));
        bar.NameBox.Text = "B";
        Press(bar, Key.Enter);
        Assert.Equal((true, "같은 이름의 세트가 있습니다: B"), (bar.NameBox.IsVisible, bar.StatusLine.Text));
        bar.NameBox.Text = "선화";
        Press(bar, Key.Enter);
        Assert.Equal((false, "선화"), (bar.NameBox.IsVisible, ShownText(bar.List)));

        Click(bar.RenameButton);
        bar.NameBox.Text = "버릴 이름";
        Press(bar, Key.Escape);
        Assert.False(bar.NameBox.IsVisible);
        Assert.Equal(["선화", "B"], presets.Names);
    });

    private static void Click(ButtonBase button)
    {
        button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        Idle();
    }

    /// <summary>닫힌 목록에 그려진 글자.</summary>
    private static string ShownText(DependencyObject node) => node is TextBlock text
        ? text.Text
        : string.Concat(Enumerable.Range(0, VisualTreeHelper.GetChildrenCount(node)).Select(index => ShownText(VisualTreeHelper.GetChild(node, index))));

    private static void Press(PresetBar bar, Key key)
    {
        bar.NameBox.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(bar), 0, key) { RoutedEvent = Keyboard.KeyDownEvent });
        Idle();
    }

    private static void Idle() => Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);

    // WPF 창은 STA 스레드에서만 만들 수 있다
    private static void Run(string[] names, Action<PresetListViewModel, PresetBar> action)
    {
        Exception? error = null;
        var thread = new Thread(() => error = Record.Exception(() =>
        {
            var slots = new SlotListViewModel(new SlotSettings?[SlotListViewModel.SlotCount], NullLog.Instance);
            var presets = new PresetListViewModel([.. names.Select(name => new PresetSettings { Name = name })], slots, _ => true);
            var bar = new PresetBar { DataContext = presets };
            var window = new Window { Content = bar, Width = 850, Height = 200, ShowActivated = false };
            window.Show();
            Idle();
            action(presets, bar);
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

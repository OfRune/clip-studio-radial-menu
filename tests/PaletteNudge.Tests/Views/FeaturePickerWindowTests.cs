using System.Reflection;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;
using PaletteNudge.Features;
using PaletteNudge.Logging;
using PaletteNudge.Settings;
using PaletteNudge.Slots;
using PaletteNudge.Tools;
using PaletteNudge.Views;

namespace PaletteNudge.Tests.Views;

/// <summary>슬롯 줄의 기능 고르기 목록 창(shortcut-mapping FR-003, D17).</summary>
public class FeaturePickerWindowTests
{
    private static readonly FeatureDb Db = FeatureDb.FromText(
        "id,kind,stage,name,description,command,defaultKeys,steps\n"
        + "F1,shortcut,파일,저장,,filesave,,\n"
        + "F2,shortcut,파일,열기,,fileopen,,\n");

    private static readonly FeatureKeys Keys = new([new MenuShortcut("filesave", "S", 4)], _ => null);

    [Fact]
    public void 기능을_고르고_연결을_누르면_그_슬롯에_연결하고_닫는다()
    {
        RunOnStaThread(() =>
        {
            var (slots, window) = Open(slot: 1);
            Assert.Equal("슬롯 2에 연결할 기능 고르기", window.Title);
            Assert.False(window.LinkButton.IsEnabled);

            window.List.SelectedItem = RowOf(window, "F1");
            Assert.Equal((true, "고른 기능: 저장  (Ctrl+S)"), (window.LinkButton.IsEnabled, window.GuideText.Text));
            Click(window.LinkButton);

            Assert.False(window.IsVisible);
            Assert.Equal("F1", slots.Slots[1].Link?.FeatureId);
            Assert.Null(slots.Slots[0].Link);
            Assert.False(slots.CanPickFeature);
        });
    }

    [Fact]
    public void 찾으면_목록을_줄이고_고를_수_없는_기능은_이유를_보이며_창을_열어_둔다()
    {
        RunOnStaThread(() =>
        {
            var (slots, window) = Open(slot: 0);
            window.SearchBox.Text = "열기";
            Assert.Equal(["F2"], window.List.Items.Cast<FeatureRow>().Select(row => row.Item.Id));

            window.List.SelectedItem = RowOf(window, "F2");
            Click(window.LinkButton);

            Assert.False(window.LinkButton.IsEnabled);
            Assert.Equal("열기: 연결할 수 없습니다(단축키 기능 · 파일 · 단축키 없음)", window.GuideText.Text);
            Assert.True(window.IsVisible);
            Assert.Null(slots.Slots[0].Link);
            window.Close();
        });
    }

    [Fact]
    public void 닫기나_Esc를_누르거나_창_밖을_누르면_연결하지_않고_닫고_다시_열면_검색어를_비운다()
    {
        RunOnStaThread(() =>
        {
            var (slots, closed) = Open(slot: 0);
            closed.SearchBox.Text = "저장";
            closed.List.SelectedItem = RowOf(closed, "F1");
            Click(closed.CloseButton);

            var (_, escaped) = Open(slots, slot: 0);
            Assert.Equal(("", 2), (escaped.SearchBox.Text, escaped.List.Items.Count));
            escaped.List.SelectedItem = RowOf(escaped, "F1");
            var escape = new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(escaped), 0, Key.Escape)
            {
                RoutedEvent = Keyboard.PreviewKeyDownEvent,
            };
            escaped.SearchBox.RaiseEvent(escape);

            var (_, deactivated) = Open(slots, slot: 0);
            deactivated.List.SelectedItem = RowOf(deactivated, "F1");
            typeof(Window).GetMethod("OnDeactivated", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(deactivated, [EventArgs.Empty]);

            Assert.True(escape.Handled);
            Assert.Equal((false, false, false), (closed.IsVisible, escaped.IsVisible, deactivated.IsVisible));
            Assert.Null(slots.Slots[0].Link);
            Assert.False(slots.CanPickFeature);
        });
    }

    private static FeatureRow RowOf(FeaturePickerWindow window, string id) =>
        window.List.Items.Cast<FeatureRow>().Single(row => row.Item.Id == id);

    private static (SlotListViewModel Slots, FeaturePickerWindow Window) Open(int slot)
    {
        var slots = new SlotListViewModel(new SlotSettings?[SlotListViewModel.SlotCount], NullLog.Instance);
        slots.UseFeatures(Db, Keys);
        return Open(slots, slot);
    }

    private static (SlotListViewModel Slots, FeaturePickerWindow Window) Open(SlotListViewModel slots, int slot)
    {
        // 다른 시험이 띄운 창이 활성이 되어도 이 창이 비활성으로 닫히지 않게, 활성으로 띄우지 않는다
        var window = new FeaturePickerWindow(slots, slots.Slots[slot], new FeatureListViewModel(Db, Keys)) { ShowActivated = false };
        window.Show();
        return (slots, window);
    }

    private static void Click(ButtonBase button)
    {
        button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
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

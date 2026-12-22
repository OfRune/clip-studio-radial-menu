using System.Reflection;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;
using PaletteNudge.Logging;
using PaletteNudge.Relay;
using PaletteNudge.Settings;
using PaletteNudge.Slots;
using PaletteNudge.Tools;
using PaletteNudge.Views;

namespace PaletteNudge.Tests.Views;

/// <summary>슬롯 줄의 서브툴 고르기 목록 창(FR-042).</summary>
public class ToolPickerWindowTests
{
    [Fact]
    public void 연결할_수_있는_줄을_고르고_연결을_누르면_그_슬롯에_연결하고_닫는다()
    {
        RunOnStaThread(() =>
        {
            var (slots, window) = Open(slot: 1);
            slots.Select(Item("G", "G펜"));
            Assert.Equal("슬롯 2에 연결할 서브툴 고르기", window.Title);

            Click(window.LinkButton);

            Assert.False(window.IsVisible);
            Assert.Equal("G", slots.Slots[1].Link?.SubToolUuid);
            Assert.Null(slots.Slots[0].Link);
            Assert.False(slots.CanPick);
        });
    }

    [Fact]
    public void 닫기나_Esc를_누르거나_창_밖을_누르면_연결하지_않고_닫는다()
    {
        RunOnStaThread(() =>
        {
            var (slots, closed) = Open(slot: 0);
            slots.Select(Item("G", "G펜"));
            Click(closed.CloseButton);

            var (_, escaped) = Open(slots, slot: 0);
            slots.Select(Item("G", "G펜"));
            var escape = new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(escaped), 0, Key.Escape)
            {
                RoutedEvent = Keyboard.PreviewKeyDownEvent,
            };
            escaped.Tools.RaiseEvent(escape);

            var (_, deactivated) = Open(slots, slot: 0);
            slots.Select(Item("G", "G펜"));
            typeof(Window).GetMethod("OnDeactivated", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(deactivated, [EventArgs.Empty]);

            Assert.True(escape.Handled);
            Assert.Equal((false, false, false), (closed.IsVisible, escaped.IsVisible, deactivated.IsVisible));
            Assert.Null(slots.Slots[0].Link);
            Assert.False(slots.CanPick);
        });
    }

    [Fact]
    public void 연결할_수_없는_줄은_연결하지_않고_창을_열어_둔다()
    {
        RunOnStaThread(() =>
        {
            var (slots, window) = Open(slot: 0);
            // 키 순서가 없는 서브툴(기준 키가 겹치는 그룹 등)
            slots.Select(new ToolTreeItem("없는 펜", "기준 키 F13: 메뉴 명령이나 자동 동작과 겹침", [], SubToolUuid: "X"));

            Click(window.LinkButton);

            Assert.False(window.LinkButton.IsEnabled);
            Assert.True(window.IsVisible);
            Assert.Null(slots.Slots[0].Link);
            window.Close();
        });
    }

    [Fact]
    public void 기준_키가_없는_그룹의_서브툴은_창을_닫은_뒤에_첫_설정_도움을_요청한다()
    {
        RunOnStaThread(() =>
        {
            var (slots, window) = Open(slot: 0, subToolKey: 0);
            bool? wasVisible = null;
            slots.BaseKeyRequested += (_, _) => wasVisible = window.IsVisible;
            slots.Select(Item("G", "G펜"));

            Click(window.LinkButton);

            Assert.False(wasVisible);
            Assert.Equal("G", slots.Slots[0].Link?.SubToolUuid);
        });
    }

    private static ToolTreeItem Item(string uuid, string name) => new(name, "", [], new KeySequence(name, [0x7C]), uuid);

    /// <param name="subToolKey">G펜의 단축키. 0이면 그룹에 기준 키가 없다.</param>
    private static (SlotListViewModel Slots, ToolPickerWindow Window) Open(int slot, int subToolKey = 49)
    {
        var slots = new SlotListViewModel(new SlotSettings?[SlotListViewModel.SlotCount], NullLog.Instance);
        slots.UseTools(new KeySequenceBuilder(
            ToolReadResult.Empty with
            {
                Tools = [new Tool("T", "펜", [new SubToolGroup("S", "펜", [new SubTool("G", "G펜", subToolKey)])])],
                UsedKeys = subToolKey == 0 ? [] : [subToolKey],
            },
            new HashSet<string>()));
        return Open(slots, slot);
    }

    private static (SlotListViewModel Slots, ToolPickerWindow Window) Open(SlotListViewModel slots, int slot)
    {
        // 다른 시험이 띄운 창이 활성이 되어도 이 창이 비활성으로 닫히지 않게, 활성으로 띄우지 않는다
        var window = new ToolPickerWindow(slots, slots.Slots[slot], new ToolListViewModel(new ToolCatalog(NullLog.Instance)))
        {
            ShowActivated = false,
        };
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

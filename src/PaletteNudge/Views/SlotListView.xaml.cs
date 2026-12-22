using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using PaletteNudge.Slots;

namespace PaletteNudge.Views;

/// <summary>"슬롯" 탭: 슬롯 키 지정과 연결. 화면에 묶인 <see cref="SlotListViewModel"/>만 다룬다.</summary>
public partial class SlotListView : UserControl
{
    public SlotListView() => InitializeComponent();

    /// <summary>슬롯 줄의 "서브툴 고르기"를 눌렀다. 목록 창은 도구 정보를 가진 창이 연다.</summary>
    internal event Action<SlotRow>? PickRequested;

    private SlotListViewModel Slots => (SlotListViewModel)DataContext;

    private static SlotRow SlotOf(object sender) => (SlotRow)((FrameworkElement)sender).DataContext;

    private void OnSlotKeyClick(object sender, RoutedEventArgs e) => SlotOf(sender).StartCapture();

    private void OnClearSlotKeyClick(object sender, RoutedEventArgs e) => SlotOf(sender).Clear();

    private void OnLinkClick(object sender, RoutedEventArgs e) => Slots.LinkCombination(SlotOf(sender));

    private void OnPickClick(object sender, RoutedEventArgs e) => PickRequested?.Invoke(SlotOf(sender));

    private void OnUnlinkClick(object sender, RoutedEventArgs e) => Slots.Unlink(SlotOf(sender));

    private async void OnTestClick(object sender, RoutedEventArgs e) => await Slots.TestAsync(SlotOf(sender));

    private void OnSlotKeyLostFocus(object sender, KeyboardFocusChangedEventArgs e) => SlotOf(sender).CancelCapture();

    /// <summary>키를 받는 동안에는 Enter, Alt, F10처럼 창이 쓰는 키도 슬롯 키 입력으로 다룬다(FR-041).</summary>
    private void OnSlotKeyDown(object sender, KeyEventArgs e)
    {
        var key = e.Key switch
        {
            Key.System => e.SystemKey,
            Key.ImeProcessed => e.ImeProcessedKey,
            Key.DeadCharProcessed => e.DeadCharProcessedKey,
            _ => e.Key,
        };
        e.Handled = SlotOf(sender).HandleKey(key, Keyboard.Modifiers != ModifierKeys.None, e.IsRepeat);
    }
}

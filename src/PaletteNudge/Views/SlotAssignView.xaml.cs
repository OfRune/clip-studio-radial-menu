using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using PaletteNudge.Assign;
using PaletteNudge.Slots;

namespace PaletteNudge.Views;

/// <summary>"슬롯" 탭: 왼쪽에서 칸을 고르고 오른쪽 항목을 눌러 연결한다(ui-ux FR-042). 화면에 묶인 <see cref="SlotAssignViewModel"/>만 다룬다.</summary>
public partial class SlotAssignView : UserControl
{
    /// <summary>항목 목록에서 누른 줄. 같은 줄에서 떼야 연결한다.</summary>
    private ItemRow? _pressed;

    public SlotAssignView() => InitializeComponent();

    /// <summary>CSP를 찾지 못했다는 안내에서 "CSP 연결로 가기"를 눌렀다.</summary>
    internal event EventHandler? GoToCspRequested;

    /// <summary>도구 정보를 읽지 못했다는 안내에서 "도구 정보 다시 읽기"를 눌렀다.</summary>
    internal event EventHandler? ReloadToolsRequested;

    private SlotAssignViewModel Assign => (SlotAssignViewModel)DataContext;

    private static SlotRow SlotOf(object sender) => (SlotRow)((FrameworkElement)sender).DataContext;

    /// <summary>슬롯 키나 퀵슬롯 키의 입력칸.</summary>
    private static KeyInput InputOf(object sender) => (KeyInput)((FrameworkElement)sender).DataContext;

    /// <summary>누른 곳의 줄. 빈 곳, 스크롤 막대면 null.</summary>
    private static ItemRow? RowAt(object source)
    {
        for (var node = source as DependencyObject; node is not null; node = VisualTreeHelper.GetParent(node))
        {
            if (node is ListBoxItem item)
            {
                return item.DataContext as ItemRow;
            }
        }

        return null;
    }

    private void OnSlotKeyClick(object sender, RoutedEventArgs e) => InputOf(sender).StartCapture();

    private void OnClearSlotKeyClick(object sender, RoutedEventArgs e) => InputOf(sender).Clear();

    private void OnGoToCspClick(object sender, RoutedEventArgs e) => GoToCspRequested?.Invoke(this, EventArgs.Empty);

    private void OnReloadToolsClick(object sender, RoutedEventArgs e) => ReloadToolsRequested?.Invoke(this, EventArgs.Empty);

    private void OnUnlinkClick(object sender, RoutedEventArgs e) => Assign.Slots.Unlink(SlotOf(sender));

    private async void OnTestClick(object sender, RoutedEventArgs e) => await Assign.Slots.TestAsync(SlotOf(sender));

    // 두 번 누르기의 둘째 누름은 버린다. 받으면 같은 항목이 다음 칸에도 들어간다
    private void OnItemMouseDown(object sender, MouseButtonEventArgs e) => _pressed = e.ClickCount == 1 ? RowAt(e.OriginalSource) : null;

    private void OnItemMouseUp(object sender, MouseButtonEventArgs e)
    {
        var pressed = _pressed;
        _pressed = null;
        if (pressed is not null && RowAt(e.OriginalSource)?.Key == pressed.Key)
        {
            Assign.Assign(pressed);
        }
    }

    private void OnItemKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || ItemList.SelectedItem is not ItemRow row)
        {
            return;
        }

        // 누르고 있는 동안 이어지는 Enter로 다음 칸까지 채우지 않는다
        if (!e.IsRepeat)
        {
            Assign.Assign(row);
        }

        e.Handled = true;
    }

    private void OnSlotKeyLostFocus(object sender, KeyboardFocusChangedEventArgs e) => InputOf(sender).CancelCapture();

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
        e.Handled = InputOf(sender).HandleKey(key, Keyboard.Modifiers != ModifierKeys.None, e.IsRepeat);
    }
}

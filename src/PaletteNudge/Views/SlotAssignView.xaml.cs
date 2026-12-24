using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using PaletteNudge.Assign;
using PaletteNudge.Slots;

namespace PaletteNudge.Views;

/// <summary>"슬롯" 탭: 왼쪽 원에서 칸을 고르고 오른쪽 항목을 눌러 연결한다(ui-ux FR-042, FR-058). 화면에 묶인 <see cref="SlotAssignViewModel"/>만 다룬다.</summary>
public partial class SlotAssignView : UserControl
{
    /// <summary>항목 목록에서 누른 줄. 같은 줄에서 떼야 연결한다.</summary>
    private ItemRow? _pressed;

    /// <summary>칸 목록에서 누른 칸. 끌면 다른 칸과 맞바꾼다.</summary>
    private SlotRow? _pressedSlot;
    private Point _pressedAt;

    /// <summary>끌어 온 것을 놓을 칸으로 표시한 줄.</summary>
    private ListBoxItem? _dropTarget;

    public SlotAssignView() => InitializeComponent();

    /// <summary>CSP를 찾지 못했다는 안내에서 "CSP 연결로 가기"를 눌렀다.</summary>
    internal event EventHandler? GoToCspRequested;

    /// <summary>도구 정보를 읽지 못했다는 안내에서 "도구 정보 다시 읽기"를 눌렀다.</summary>
    internal event EventHandler? ReloadToolsRequested;

    private SlotAssignViewModel Assign => (SlotAssignViewModel)DataContext;

    private static SlotRow SlotOf(object sender) => (SlotRow)((FrameworkElement)sender).DataContext;

    /// <summary>슬롯 키나 퀵슬롯 키의 입력칸.</summary>
    private static KeyInput InputOf(object sender) => (KeyInput)((FrameworkElement)sender).DataContext;

    /// <summary>누른 곳의 줄. 버튼이나 빈 곳, 스크롤 막대면 null.</summary>
    private static ListBoxItem? ContainerAt(object source)
    {
        for (var node = source as DependencyObject; node is not null and not ButtonBase; node = VisualTreeHelper.GetParent(node))
        {
            if (node is ListBoxItem item)
            {
                return item;
            }
        }

        return null;
    }

    private static T? RowAt<T>(object source)
        where T : class => ContainerAt(source)?.DataContext as T;

    /// <summary>끌기로 볼 만큼 움직였는지. 누르다 조금 흔들린 것은 누르기로 둔다.</summary>
    private bool IsDragging(MouseEventArgs e)
    {
        var moved = e.GetPosition(this) - _pressedAt;
        return e.LeftButton == MouseButtonState.Pressed
            && (Math.Abs(moved.X) >= SystemParameters.MinimumHorizontalDragDistance || Math.Abs(moved.Y) >= SystemParameters.MinimumVerticalDragDistance);
    }

    private void OnSlotKeyClick(object sender, RoutedEventArgs e) => InputOf(sender).StartCapture();

    private void OnClearSlotKeyClick(object sender, RoutedEventArgs e) => InputOf(sender).Clear();

    private void OnGoToCspClick(object sender, RoutedEventArgs e) => GoToCspRequested?.Invoke(this, EventArgs.Empty);

    private void OnReloadToolsClick(object sender, RoutedEventArgs e) => ReloadToolsRequested?.Invoke(this, EventArgs.Empty);

    private void OnSaveLabelClick(object sender, RoutedEventArgs e) => Assign.SaveLabel(LabelBox.Text);

    private void OnLabelKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            Assign.SaveLabel(LabelBox.Text);
            e.Handled = true;
        }
    }

    private void OnUnlinkClick(object sender, RoutedEventArgs e) => Assign.Slots.Unlink(SlotOf(sender));

    private async void OnTestClick(object sender, RoutedEventArgs e) => await Assign.Slots.TestAsync(SlotOf(sender));

    private void OnFillClick(object sender, RoutedEventArgs e) => Assign.Fill((ItemRow)((FrameworkElement)sender).DataContext);

    private void OnItemMouseDown(object sender, MouseButtonEventArgs e)
    {
        // 두 번 누르기의 둘째 누름은 버린다. 받으면 같은 항목이 다음 칸에도 들어간다
        _pressed = e.ClickCount == 1 ? RowAt<ItemRow>(e.OriginalSource) : null;
        _pressedAt = e.GetPosition(this);
    }

    private void OnItemMouseMove(object sender, MouseEventArgs e)
    {
        if (_pressed is { IsItem: true } row && IsDragging(e))
        {
            // 끌어 놓은 뒤의 뗌을 누르기로 보지 않는다
            _pressed = null;
            DragDrop.DoDragDrop(ItemList, new DataObject(typeof(ItemRow), row), DragDropEffects.Copy);
        }
    }

    private void OnSlotMouseDown(object sender, MouseButtonEventArgs e)
    {
        _pressedSlot = RowAt<SlotRow>(e.OriginalSource);
        _pressedAt = e.GetPosition(this);
    }

    /// <summary>방향키로 옆 조각을 고른다. 오른쪽·아래는 시계 방향, 왼쪽·위는 반대 방향이고 8번 다음은 1번이다(FR-058).</summary>
    private void OnSlotListKeyDown(object sender, KeyEventArgs e)
    {
        var count = SlotList.Items.Count;
        int? index = e.Key switch
        {
            Key.Right or Key.Down => (SlotList.SelectedIndex + 1) % count,
            Key.Left or Key.Up => (SlotList.SelectedIndex + count - 1) % count,
            Key.Home => 0,
            Key.End => count - 1,
            _ => null,
        };
        if (index is not { } next)
        {
            return;
        }

        SlotList.SelectedIndex = next;
        (SlotList.ItemContainerGenerator.ContainerFromIndex(next) as ListBoxItem)?.Focus();
        e.Handled = true;
    }

    private void OnSlotMouseMove(object sender, MouseEventArgs e)
    {
        if (_pressedSlot is { Link: not null } slot && IsDragging(e))
        {
            _pressedSlot = null;
            DragDrop.DoDragDrop(SlotList, new DataObject(typeof(SlotRow), slot), DragDropEffects.Move);
        }
    }

    private void OnSlotDragOver(object sender, DragEventArgs e)
    {
        var target = ContainerAt(e.OriginalSource);
        e.Effects = target is null ? DragDropEffects.None
            : e.Data.GetDataPresent(typeof(ItemRow)) ? DragDropEffects.Copy
            : e.Data.GetDataPresent(typeof(SlotRow)) ? DragDropEffects.Move
            : DragDropEffects.None;
        MarkDropTarget(e.Effects == DragDropEffects.None ? null : target);
        e.Handled = true;
    }

    private void OnSlotDragLeave(object sender, DragEventArgs e) => MarkDropTarget(null);

    private void OnSlotDrop(object sender, DragEventArgs e)
    {
        MarkDropTarget(null);
        e.Handled = true;
        if (RowAt<SlotRow>(e.OriginalSource) is not { } slot)
        {
            return;
        }

        if (e.Data.GetData(typeof(ItemRow)) is ItemRow row)
        {
            Assign.Drop(row, slot);
        }
        else if (e.Data.GetData(typeof(SlotRow)) is SlotRow dragged)
        {
            Assign.Drop(dragged, slot);
        }
    }

    private void MarkDropTarget(ListBoxItem? target)
    {
        if (_dropTarget == target)
        {
            return;
        }

        _dropTarget?.ClearValue(TagProperty);
        _dropTarget = target;
        if (target is not null)
        {
            target.Tag = "drop";
        }
    }

    private void OnItemMouseUp(object sender, MouseButtonEventArgs e)
    {
        var pressed = _pressed;
        _pressed = null;
        if (pressed is not null && RowAt<ItemRow>(e.OriginalSource)?.Key == pressed.Key)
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

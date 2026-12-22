using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using PaletteNudge.Slots;
using PaletteNudge.Tools;

namespace PaletteNudge.Views;

/// <summary>
/// 슬롯 줄의 "서브툴 고르기"로 여는 목록(FR-042). 서브툴, 도구, 그룹을 골라 연결 버튼이나 Enter, 두 번 누르기로 그 슬롯에 연결하고 닫는다.
/// Esc나 창 밖을 누르면 연결하지 않고 닫는다.
/// </summary>
public partial class ToolPickerWindow : Window
{
    private readonly SlotListViewModel _slots;
    private readonly SlotRow _slot;
    private bool _isClosing;
    private bool _linksOnClose;

    internal ToolPickerWindow(SlotListViewModel slots, SlotRow slot, ToolListViewModel tools)
    {
        InitializeComponent();
        (_slots, _slot) = (slots, slot);
        Title = slot.PickTitle;
        DataContext = slots;
        tools.SearchText = "";
        Tools.DataContext = tools;
        slots.Select(null);
        Tools.Selected += slots.Select;
        Tools.Confirmed += Link;
        Deactivated += (_, _) => CloseOnce();
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        _isClosing = true;
        base.OnClosing(e);
    }

    protected override void OnClosed(EventArgs e)
    {
        Tools.Selected -= _slots.Select;
        // 연결하면 첫 설정 도움 창이 열릴 수 있으므로 이 창을 닫은 뒤에 연결한다
        if (_linksOnClose)
        {
            _slots.LinkPicked(_slot);
        }

        _slots.Select(null);
        base.OnClosed(e);
    }

    private void OnLinkClick(object sender, RoutedEventArgs e) => Link();

    private void OnCloseClick(object sender, RoutedEventArgs e) => CloseOnce();

    // 대화 상자로 띄우지 않은 창은 IsCancel로 닫히지 않으므로 Esc를 직접 받는다. 검색 칸에 글자를 쓰는 중이어도 닫는다
    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            CloseOnce();
        }
    }

    private void Link()
    {
        if (_slots.CanPick && !_isClosing)
        {
            _linksOnClose = true;
            Close();
        }
    }

    private void CloseOnce()
    {
        if (!_isClosing)
        {
            Close();
        }
    }
}

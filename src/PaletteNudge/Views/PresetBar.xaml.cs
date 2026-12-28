using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using PaletteNudge.Presets;

namespace PaletteNudge.Views;

/// <summary>슬롯 영역 위쪽의 세트 줄: 이전·다음, 목록에서 골라 전환, 새 세트, 이름 변경, 삭제, 되돌리기, 세트 키 지정(preset FR-011~013, ui-ux FR-036, FR-042).</summary>
public partial class PresetBar : UserControl
{
    public PresetBar() => InitializeComponent();

    private PresetListViewModel Presets => (PresetListViewModel)DataContext;

    private void OnPreviousClick(object sender, RoutedEventArgs e) => Presets.Move(-1);

    private void OnNextClick(object sender, RoutedEventArgs e) => Presets.Move(1);

    private void OnAddClick(object sender, RoutedEventArgs e) => Presets.Add();

    private void OnDeleteClick(object sender, RoutedEventArgs e) => Presets.Delete();

    private void OnUndoClick(object sender, RoutedEventArgs e) => Presets.Undo();

    private void OnRenameClick(object sender, RoutedEventArgs e)
    {
        Presets.StartRename();
        NameBox.Focus();
        NameBox.SelectAll();
    }

    private void OnRenameOkClick(object sender, RoutedEventArgs e) => FinishRename(isCanceled: false);

    private void OnRenameCancelClick(object sender, RoutedEventArgs e) => FinishRename(isCanceled: true);

    private void OnNameKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key is Key.Enter or Key.Escape)
        {
            FinishRename(isCanceled: e.Key == Key.Escape);
            e.Handled = true;
        }
    }

    private void FinishRename(bool isCanceled)
    {
        if (isCanceled)
        {
            Presets.CancelRename();
        }
        else
        {
            Presets.Rename();
        }

        // 쓸 수 없는 이름이면 입력칸이 남아 있으므로 바로 고쳐 적게 한다
        Control next = Presets.IsRenaming ? NameBox : RenameButton;
        next.Focus();
    }
}

using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using PaletteNudge.Presets;

namespace PaletteNudge.Views;

/// <summary>"프리셋" 탭: 지금 연결 저장, 적용, 이름 바꾸기, 지우기(preset FR-011~013).</summary>
public partial class PresetView : UserControl
{
    public PresetView() => InitializeComponent();

    private PresetListViewModel Presets => (PresetListViewModel)DataContext;

    private void OnSaveClick(object sender, RoutedEventArgs e) => Presets.Save();

    private void OnApplyClick(object sender, RoutedEventArgs e) => Presets.ApplySelected();

    private void OnRenameClick(object sender, RoutedEventArgs e) => Presets.RenameSelected();

    private void OnDeleteClick(object sender, RoutedEventArgs e) => Presets.DeleteSelected();

    private void OnListDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is DependencyObject source && ItemsControl.ContainerFromElement(List, source) is ListBoxItem)
        {
            Presets.ApplySelected();
        }
    }
}

using System.Windows;
using System.Windows.Controls;
using PaletteNudge.Presets;

namespace PaletteNudge.Views;

/// <summary>"세트" 탭: 목록에서 골라 전환, 새 세트, 이름 변경, 삭제(preset FR-011~013).</summary>
public partial class PresetView : UserControl
{
    public PresetView() => InitializeComponent();

    private PresetListViewModel Presets => (PresetListViewModel)DataContext;

    private void OnAddClick(object sender, RoutedEventArgs e) => Presets.Add();

    private void OnRenameClick(object sender, RoutedEventArgs e) => Presets.Rename();

    private void OnDeleteClick(object sender, RoutedEventArgs e) => Presets.Delete();
}

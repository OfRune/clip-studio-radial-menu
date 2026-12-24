using System.Windows;
using PaletteNudge.Presets;

namespace PaletteNudge.Views;

/// <summary>파일의 세트 중 가져올 것을 고르고 확인하는 창(settings-storage FR-015). 가져오기를 누르면 true로 닫힌다.</summary>
public partial class PresetImportWindow : Window
{
    internal PresetImportWindow(PresetImportViewModel presets)
    {
        InitializeComponent();
        DataContext = presets;
    }

    private void OnImportClick(object sender, RoutedEventArgs e) => DialogResult = true;
}

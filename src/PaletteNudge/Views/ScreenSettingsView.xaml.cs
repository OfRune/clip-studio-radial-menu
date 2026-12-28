using System.Windows;
using System.Windows.Controls;
using PaletteNudge.QuickSlot;

namespace PaletteNudge.Views;

/// <summary>"화면" 탭: 색 테마(app-ui FR-056), 원형 퀵슬롯 크기(ui-ux FR-057), 미리 보기(app-ui FR-059).</summary>
public partial class ScreenSettingsView : UserControl
{
    public ScreenSettingsView() => InitializeComponent();

    private void OnResetSizeClick(object sender, RoutedEventArgs e) => ((QuickSlotSizeViewModel)SizeArea.DataContext).Reset();
}

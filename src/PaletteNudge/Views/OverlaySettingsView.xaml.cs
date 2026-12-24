using System.Windows;
using System.Windows.Controls;
using PaletteNudge.Overlay;

namespace PaletteNudge.Views;

/// <summary>"화면" 탭: 색 테마(app-ui FR-056)와 오버레이 켜기, 크기, 불투명도, 위치 초기화(ui-ux FR-045).</summary>
public partial class OverlaySettingsView : UserControl
{
    public OverlaySettingsView() => InitializeComponent();

    private void OnResetPositionClick(object sender, RoutedEventArgs e) => ((OverlaySettingsViewModel)DataContext).ResetPosition();
}

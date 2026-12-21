using System.Windows;
using System.Windows.Controls;
using PaletteNudge.Relay;
using PaletteNudge.Strings;

namespace PaletteNudge.Views;

/// <summary>"정보" 영역: 앱 버전, 앱이 받는 키 설명, 트레이 아이콘 고정 안내, 로그 폴더, 개발용 시험(FR-033).</summary>
public partial class InfoView : UserControl
{
    public InfoView()
    {
        InitializeComponent();
        VersionText.Text = Ui.Format("info.version", typeof(InfoView).Assembly.GetName().Version?.ToString(3) ?? "");
    }

    public event EventHandler? OpenLogFolderRequested;

    private SendTestViewModel SendTest => (SendTestViewModel)SendTestArea.DataContext;

    private void OnOpenLogFolderClick(object sender, RoutedEventArgs e) => OpenLogFolderRequested?.Invoke(this, EventArgs.Empty);

    private async void OnSendTestClick(object sender, RoutedEventArgs e) => await SendTest.SendAsync();

    private void OnCancelSendTestClick(object sender, RoutedEventArgs e) => SendTest.Cancel();
}

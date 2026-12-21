using System.Windows;
using System.Windows.Controls;
using PaletteNudge.Relay;
using PaletteNudge.Strings;

namespace PaletteNudge.Views;

/// <summary>"정보" 영역: 앱 버전, 앱이 받는 키 설명, 트레이 아이콘 고정 안내, 로그 폴더 열기와 지우기, 개발용 시험(FR-033).</summary>
public partial class InfoView : UserControl
{
    public InfoView()
    {
        InitializeComponent();
        VersionText.Text = Ui.Format("info.version", typeof(InfoView).Assembly.GetName().Version?.ToString(3) ?? "");
    }

    public event EventHandler? OpenLogFolderRequested;

    public event EventHandler? ClearLogsRequested;

    /// <summary>로그 기능을 뺐으면(NullLog) 로그 버튼을 숨긴다.</summary>
    public bool ShowsLogButtons
    {
        get => LogButtons.Visibility == Visibility.Visible;
        set => LogButtons.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
    }

    private SendTestViewModel SendTest => (SendTestViewModel)SendTestArea.DataContext;

    private void OnOpenLogFolderClick(object sender, RoutedEventArgs e) => OpenLogFolderRequested?.Invoke(this, EventArgs.Empty);

    private void OnClearLogsClick(object sender, RoutedEventArgs e) => ClearLogsRequested?.Invoke(this, EventArgs.Empty);

    private async void OnSendTestClick(object sender, RoutedEventArgs e) => await SendTest.SendAsync();

    private void OnCancelSendTestClick(object sender, RoutedEventArgs e) => SendTest.Cancel();
}

using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using PaletteNudge.Csp;
using PaletteNudge.Relay;
using PaletteNudge.Strings;

namespace PaletteNudge.Views;

/// <summary>"CSP 연결" 탭: CSP 상태와 키 전송 시험. 화면 밖의 일(다시 찾기, 기준 키 지정, 로그 폴더)은 이벤트로 창에 맡긴다.</summary>
public partial class CspConnectionView : UserControl
{
    public CspConnectionView() => InitializeComponent();

    /// <summary>CSP를 다시 찾아 달라는 요청. 직접 지정 경로가 바뀐 뒤에도 온다.</summary>
    public event EventHandler? DetectRequested;

    public event EventHandler? SetupRequested;

    public event EventHandler? OpenLogFolderRequested;

    private CspStatusViewModel Status => (CspStatusViewModel)DataContext;

    private SendTestViewModel SendTest => (SendTestViewModel)SendTestArea.DataContext;

    private void OnDetectAgainClick(object sender, RoutedEventArgs e) => DetectRequested?.Invoke(this, EventArgs.Empty);

    private void OnDetectAutomaticallyClick(object sender, RoutedEventArgs e)
    {
        Status.ClearManual();
        DetectRequested?.Invoke(this, EventArgs.Empty);
    }

    private void OnChooseExeClick(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = Ui.Get("csp.chooseExeTitle"),
            Filter = Ui.Format("csp.chooseExeFilter", CspLocator.ExeName),
        };
        if (dialog.ShowDialog(Window.GetWindow(this)) == true && Status.TrySetManualExe(dialog.FileName))
        {
            DetectRequested?.Invoke(this, EventArgs.Empty);
        }
    }

    private void OnChooseFolderClick(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog { Title = Ui.Get("csp.chooseFolderTitle") };
        if (dialog.ShowDialog(Window.GetWindow(this)) == true && Status.TrySetManualFolder(dialog.FolderName))
        {
            DetectRequested?.Invoke(this, EventArgs.Empty);
        }
    }

    private void OnSetupClick(object sender, RoutedEventArgs e) => SetupRequested?.Invoke(this, EventArgs.Empty);

    private async void OnSendTestClick(object sender, RoutedEventArgs e) => await SendTest.SendAsync();

    private void OnCancelSendTestClick(object sender, RoutedEventArgs e) => SendTest.Cancel();

    private void OnOpenLogFolderClick(object sender, RoutedEventArgs e) => OpenLogFolderRequested?.Invoke(this, EventArgs.Empty);
}

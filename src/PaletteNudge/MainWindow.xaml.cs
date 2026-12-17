using System.Windows;
using Microsoft.Win32;
using PaletteNudge.Csp;
using PaletteNudge.Relay;

namespace PaletteNudge;

public partial class MainWindow : Window
{
    private readonly CspLocator _cspLocator = new(new WindowsCspInstallClues());
    private readonly CspSettingsLocator _settingsLocator = CspSettingsLocator.ForCurrentUser();
    private readonly CspStatusViewModel _cspStatus = new();
    private readonly SendTestViewModel _sendTest = new(TestSender.ForWindows());

    public MainWindow()
    {
        InitializeComponent();
        DataContext = _cspStatus;
        SendTestArea.DataContext = _sendTest;
        Loaded += async (_, _) => await DetectCspAsync();
    }

    private async Task DetectCspAsync()
    {
        _cspStatus.StartDetecting();
        var (manualExe, manualFolder) = (_cspStatus.ManualExePath, _cspStatus.ManualFolder);
        try
        {
            var (install, folders) = await Task.Run(() =>
                (_cspLocator.FindInstall(manualExe), _settingsLocator.FindFolders(manualFolder)));
            _cspStatus.Show(install, folders);
        }
        catch (Exception e)
        {
            // 예상한 조회 실패는 찾는 쪽에서 건너뛴다. 그 밖의 오류도 앱을 끄지 않고 알려서 다시 찾거나 직접 지정할 수 있게 한다
            _cspStatus.ShowFailure(e.Message);
        }
    }

    private async void OnSendTestClick(object sender, RoutedEventArgs e) => await _sendTest.SendAsync();

    private async void OnDetectAgainClick(object sender, RoutedEventArgs e) => await DetectCspAsync();

    private async void OnDetectAutomaticallyClick(object sender, RoutedEventArgs e)
    {
        _cspStatus.ClearManual();
        await DetectCspAsync();
    }

    private async void OnChooseExeClick(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "CSP 실행 파일 고르기",
            Filter = $"CSP 실행 파일|{CspLocator.ExeName}|실행 파일|*.exe",
        };
        if (dialog.ShowDialog(this) == true && _cspStatus.TrySetManualExe(dialog.FileName))
        {
            await DetectCspAsync();
        }
    }

    private async void OnChooseFolderClick(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog { Title = "CSP 설정 폴더 고르기(안에 Tool 폴더가 있는 폴더)" };
        if (dialog.ShowDialog(this) == true && _cspStatus.TrySetManualFolder(dialog.FolderName))
        {
            await DetectCspAsync();
        }
    }
}

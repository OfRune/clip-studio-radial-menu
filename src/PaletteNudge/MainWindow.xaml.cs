using System.Windows;
using Microsoft.Win32;
using PaletteNudge.Csp;

namespace PaletteNudge;

public partial class MainWindow : Window
{
    private readonly CspLocator _cspLocator = new(new WindowsCspInstallClues());
    private readonly CspSettingsLocator _settingsLocator = CspSettingsLocator.ForCurrentUser();
    private readonly CspStatusViewModel _cspStatus = new();

    public MainWindow()
    {
        InitializeComponent();
        DataContext = _cspStatus;
        Loaded += async (_, _) => await DetectCspAsync();
    }

    private async Task DetectCspAsync()
    {
        _cspStatus.StartDetecting();
        var (manualExe, manualFolder) = (_cspStatus.ManualExePath, _cspStatus.ManualFolder);
        var (install, folders) = await Task.Run(() =>
            (_cspLocator.FindInstall(manualExe), _settingsLocator.FindFolders(manualFolder)));
        _cspStatus.Show(install, folders);
    }

    private async void OnDetectAgainClick(object sender, RoutedEventArgs e) => await DetectCspAsync();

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

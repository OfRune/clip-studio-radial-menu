using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Win32;
using PaletteNudge.Csp;
using PaletteNudge.Logging;
using PaletteNudge.Relay;
using PaletteNudge.Settings;
using PaletteNudge.Tools;

namespace PaletteNudge;

public partial class MainWindow : Window
{
    private static readonly TimeSpan ToolFileCheckInterval = TimeSpan.FromSeconds(2);

    private readonly CspLocator _cspLocator = new(new WindowsCspInstallClues());
    private readonly CspSettingsLocator _settingsLocator = CspSettingsLocator.ForCurrentUser();
    private readonly CspStatusViewModel _cspStatus = new();
    private readonly SendTestViewModel _sendTest;
    private readonly ToolCatalog _tools;

    private readonly SettingsStore _settings;
    private readonly LogService _log;

    internal MainWindow(SettingsStore settings, LogService log)
    {
        _settings = settings;
        _log = log;
        _sendTest = new SendTestViewModel(TestSender.ForWindows(log), log);
        _tools = new ToolCatalog(log);
        InitializeComponent();
        DataContext = _cspStatus;
        SendTestArea.DataContext = _sendTest;
        ToolArea.DataContext = new ToolListViewModel(_tools);
        SettingsNotice.Text = settings.LoadNotice;
        if (settings.LoadNotice != "")
        {
            _log.Write("error", new { call = "SettingsStore.Load" });
        }

        _cspStatus.RestoreManual(settings.Current.Csp.ExePath, settings.Current.Csp.SettingsDir);
        _cspStatus.ManualChanged += (_, _) => SaveManualPaths();
        _cspStatus.PropertyChanged += async (_, _) => await UseSelectedToolFileAsync();
        Loaded += async (_, _) => await DetectCspAsync();

        var toolFileTimer = new DispatcherTimer { Interval = ToolFileCheckInterval };
        toolFileTimer.Tick += async (_, _) => await _tools.ReloadIfChangedAsync();
        Loaded += (_, _) => toolFileTimer.Start();
        Closed += (_, _) => toolFileTimer.Stop();
    }

    /// <summary>찾거나 고른 설정 폴더의 도구 파일을 읽는다. 찾는 중에는 결과를 기다린다.</summary>
    private async Task UseSelectedToolFileAsync()
    {
        if (_cspStatus.CanDetect)
        {
            await _tools.UseFolderAsync(_cspStatus.CanReadTools ? _cspStatus.SelectedFolder?.FolderPath : null);
        }
    }

    private void SaveManualPaths()
    {
        var csp = new CspSettings { ExePath = _cspStatus.ManualExePath, SettingsDir = _cspStatus.ManualFolder };
        if (_settings.Save(_settings.Current with { Csp = csp }))
        {
            SettingsNotice.Text = "";
            return;
        }

        SettingsNotice.Text = "설정을 저장하지 못했습니다. 바꾼 설정은 앱을 끄면 사라집니다";
        _log.Write("error", new { call = "SettingsStore.Save" });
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
            _log.Write("csp", new
            {
                exePath = install?.ExePath,
                version = install?.Version?.ToString(),
                settingsDir = _cspStatus.SelectedFolder?.FolderPath,
                toolFile = _cspStatus.SelectedFolder?.ToolFile.ToString(),
                manualExe = manualExe is not null,
                manualFolder = manualFolder is not null,
            });
        }
        catch (Exception e)
        {
            // 예상한 조회 실패는 찾는 쪽에서 건너뛴다. 그 밖의 오류도 앱을 끄지 않고 알려서 다시 찾거나 직접 지정할 수 있게 한다
            _cspStatus.ShowFailure(e.Message);
            _log.WriteError(nameof(DetectCspAsync), e);
        }
    }

    private async void OnSendTestClick(object sender, RoutedEventArgs e) => await _sendTest.SendAsync();

    private void OnOpenLogFolderClick(object sender, RoutedEventArgs e)
    {
        try
        {
            Directory.CreateDirectory(_log.Folder);
            Process.Start(new ProcessStartInfo(_log.Folder) { UseShellExecute = true })?.Dispose();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or Win32Exception)
        {
            MessageBox.Show(this, $"로그 폴더를 열지 못했습니다.\n{_log.Folder}\n{error.Message}", Title);
        }
    }

    private void OnToolSelected(object sender, RoutedPropertyChangedEventArgs<object> e) =>
        _sendTest.Select((e.NewValue as ToolTreeItem)?.Keys);

    private async void OnReloadToolsClick(object sender, RoutedEventArgs e) => await _tools.ReloadAsync();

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

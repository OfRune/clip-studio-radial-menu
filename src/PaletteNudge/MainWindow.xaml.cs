using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using PaletteNudge.Csp;
using PaletteNudge.Logging;
using PaletteNudge.Notify;
using PaletteNudge.Relay;
using PaletteNudge.Settings;
using PaletteNudge.Setup;
using PaletteNudge.Slots;
using PaletteNudge.Strings;
using PaletteNudge.Tools;

namespace PaletteNudge;

public partial class MainWindow : Window
{
    private static string SaveFailedNotice => Ui.Get("app.saveFailed");

    private static readonly TimeSpan ToolFileCheckInterval = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan PermissionCheckInterval = TimeSpan.FromSeconds(2);

    private readonly CspLocator _cspLocator = new(new WindowsCspInstallClues());
    private readonly CspSettingsLocator _settingsLocator = CspSettingsLocator.ForCurrentUser();
    private readonly CspStatusViewModel _cspStatus = new();
    private readonly RelayService _relay;
    private readonly SendTestViewModel _sendTest;
    private readonly ToolCatalog _tools;
    private readonly HotkeyService _hotkeys;
    private readonly SlotListViewModel _slots;

    private readonly SettingsStore _settings;
    private readonly ILog _log;
    private readonly NoticeService _notices;
    private bool _isSetupOpen;

    /// <param name="notices">팝업을 띄우는 곳. 없으면 Windows 팝업을 쓴다.</param>
    internal MainWindow(SettingsStore settings, ILog log, string logFolder, NoticeService? notices = null)
    {
        _settings = settings;
        _log = log;
        _notices = notices ?? NoticeService.ForWindows();
        _relay = RelayService.ForWindows(log);
        _relay.GapMs = settings.Current.InterKeyDelayMs;
        _sendTest = new SendTestViewModel(TestSender.ForWindows(_relay), _relay, CspProcess.IsRunning, log);
        _sendTest.GapChanged += (_, _) => SaveSettings(_settings.Current with { InterKeyDelayMs = _relay.GapMs });
        _tools = new ToolCatalog(log);
        InitializeComponent();
        DataContext = _cspStatus;
        CspArea.SendTestArea.DataContext = _sendTest;
        CspArea.DetectRequested += async (_, _) => await DetectCspAsync();
        CspArea.SetupRequested += (_, _) => OpenSetup();
        CspArea.OpenLogFolderRequested += (_, _) => FolderOpener.Open(this, logFolder, _notices);
        ToolArea.DataContext = new ToolListViewModel(_tools);
        ToolArea.ReloadRequested += async (_, _) => await _tools.ReloadAsync();
        var withDefaults = SlotKeyDefaults.Apply(settings.Current);
        _slots = new SlotListViewModel(withDefaults.Slots, log);
        _slots.Changed += (_, _) => SaveSettings(_settings.Current with { Slots = _slots.ToSettings() });
        SlotArea.DataContext = _slots;
        ToolArea.Selected += item =>
        {
            _sendTest.Select(item?.Keys);
            _slots.Select(item);
        };
        _hotkeys = new HotkeyService(
            (id, key) => NativeMethods.RegisterKey(new WindowInteropHelper(this).Handle, id, key),
            id => NativeMethods.UnregisterKey(new WindowInteropHelper(this).Handle, id));
        var receiver = new SlotKeyReceiver(_slots, _hotkeys, NativeMethods.IsMouseButtonDown, _relay.SendAsync, log);
        var watcher = new ActiveWindowWatcher(ActiveWindow.IsCsp);
        watcher.Changed += receiver.SetCspActive;
        Loaded += (_, _) => watcher.Start();
        Closed += (_, _) => watcher.Stop();
        SettingsNotice.Text = settings.LoadNotice;
        if (settings.LoadNotice != "")
        {
            _log.Write("error", new { call = "SettingsStore.Load" });
        }

        // 읽기 알림(깨진 파일 등)을 지우지 않도록, 저장에 실패했을 때만 알림을 덧붙인다
        if (withDefaults != settings.Current && !_settings.Save(withDefaults))
        {
            SettingsNotice.Text = string.Join(" ", new[] { settings.LoadNotice, SaveFailedNotice }.Where(text => text != ""));
            _log.Write("error", new { call = "SettingsStore.Save" });
        }

        _cspStatus.RestoreManual(settings.Current.Csp.ExePath, settings.Current.Csp.SettingsDir);
        _cspStatus.ManualChanged += (_, _) => SaveManualPaths();
        _cspStatus.PropertyChanged += async (_, _) => await UseSelectedToolFileAsync();
        _cspStatus.PropertyChanged += (_, _) => UpdateSetupButton();
        _tools.Changed += (_, _) =>
        {
            UpdateSlotLinks();
            UpdateSetupButton();
            OpenSetupOnFirstRun();
        };
        UpdateSetupButton();
        Loaded += async (_, _) => await DetectCspAsync();

        var toolFileTimer = new DispatcherTimer { Interval = ToolFileCheckInterval };
        toolFileTimer.Tick += async (_, _) => await _tools.ReloadIfChangedAsync();
        Loaded += (_, _) => toolFileTimer.Start();
        Closed += (_, _) => toolFileTimer.Stop();

        var permissionTimer = new DispatcherTimer { Interval = PermissionCheckInterval };
        permissionTimer.Tick += async (_, _) => await CheckPermissionAsync();
        Loaded += (_, _) => permissionTimer.Start();
        Closed += (_, _) => permissionTimer.Stop();
    }

    /// <summary>다시 실행한 앱의 요청으로 창을 앞으로 가져온다(FR-032). 최소화했으면 되돌린다.</summary>
    internal void BringToFront()
    {
        if (WindowState == WindowState.Minimized)
        {
            WindowState = WindowState.Normal;
        }

        Show();
        Activate();
    }

    /// <summary>표시 이름은 칸을 벗어날 때 저장하므로, 입력하던 채로 창을 닫아도 남긴다.</summary>
    protected override void OnClosing(CancelEventArgs e)
    {
        (Keyboard.FocusedElement as TextBox)?.GetBindingExpression(TextBox.TextProperty)?.UpdateSource();
        base.OnClosing(e);
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        HwndSource.FromHwnd(new WindowInteropHelper(this).Handle).AddHook(OnWindowMessage);
    }

    private nint OnWindowMessage(nint window, int message, nint wParam, nint lParam, ref bool handled)
    {
        if (message == NativeMethods.HotkeyMessage)
        {
            _hotkeys.OnMessage((int)wParam);
            handled = true;
        }

        return 0;
    }

    /// <summary>CSP의 권한이 앱보다 높으면 원인과 해결 방법을 알린다(FR-008).</summary>
    private async Task CheckPermissionAsync()
    {
        // 프로세스 목록을 읽는 동안 화면과 키 전송이 멈추지 않게 한다
        ShowPermissionNotice(await Task.Run(CspProcess.BlocksKeys));
    }

    internal void ShowPermissionNotice(bool blocksKeys) =>
        PermissionNotice.Text = blocksKeys
            ? Ui.Get("app.cspElevated")
            : "";

    /// <summary>찾거나 고른 설정 폴더의 도구 파일을 읽는다. 찾는 중에는 결과를 기다린다.</summary>
    private async Task UseSelectedToolFileAsync()
    {
        if (_cspStatus.CanDetect)
        {
            await _tools.UseFolderAsync(_cspStatus.CanReadTools ? _cspStatus.SelectedFolder?.FolderPath : null);
        }
    }

    /// <summary>읽는 중이거나 다시 읽지 못했을 때는 앞서 읽은 도구 정보로 계속 보낸다.</summary>
    private void UpdateSlotLinks()
    {
        if (!_tools.IsReading)
        {
            var isRead = _tools.LastReadAt is not null;
            _slots.UseTools(isRead ? new KeySequenceBuilder(_tools.Result, _tools.MenuKeys) : null);
            _slots.UseShortcuts(isRead ? new ShortcutConflictChecker(_tools.Result.KeyOwners, _tools.MenuCommands) : null);
        }
    }

    private void SaveManualPaths()
    {
        var csp = new CspSettings { ExePath = _cspStatus.ManualExePath, SettingsDir = _cspStatus.ManualFolder };
        SaveSettings(_settings.Current with { Csp = csp });
    }

    private void SaveSettings(AppSettings settings)
    {
        if (_settings.Save(settings))
        {
            SettingsNotice.Text = "";
            return;
        }

        SettingsNotice.Text = SaveFailedNotice;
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

    /// <summary>기준 키를 지정할 수 없는 이유. 할 수 있으면 빈 문자열.</summary>
    private string FindSetupProblem() => (_cspStatus, _tools) switch
    {
        ({ CanDetect: false }, _) or (_, { IsReading: true }) => Ui.Get("setup.blocked.reading"),
        ({ Install: null }, _) => Ui.Get("csp.notFound"),
        ({ Install.IsVerifiedVersion: false }, _) => Ui.Get("setup.blocked.version"),
        ({ CanReadTools: false }, _) or (_, { HasFailed: true }) or (_, { LastReadAt: null }) => Ui.Get("tools.notRead"),
        _ => "",
    };

    private void UpdateSetupButton()
    {
        var problem = FindSetupProblem();
        CspArea.SetupButton.IsEnabled = problem == "";
        CspArea.SetupButton.ToolTip = problem == "" ? Ui.Get("csp.setupTip") : problem;
    }

    /// <summary>첫 실행에서 CSP를 찾고 도구를 읽으면 기준 키 지정 화면을 한 번만 연다(FR-031).</summary>
    private void OpenSetupOnFirstRun()
    {
        if (!IsLoaded || _settings.Current.FirstRunSetupDone || FindSetupProblem() != "")
        {
            return;
        }

        // 읽기를 알리는 도중에 창을 띄우면 읽은 쪽이 창을 닫을 때까지 멈춘다
        Dispatcher.BeginInvoke(() =>
        {
            // 기다리는 사이 다시 읽어 두 번 예약되었을 수 있다
            if (!_settings.Current.FirstRunSetupDone)
            {
                OpenSetup();
            }
        });
    }

    private void OpenSetup()
    {
        if (_isSetupOpen || FindSetupProblem() != "" || _cspStatus is not { Install: { } install, SelectedFolder.FolderPath: { } folder })
        {
            return;
        }

        var writer = ToolWriter.ForWindows(_log);
        var setup = new BaseKeySetupViewModel(
            _tools.Result,
            _tools.MenuKeys,
            () => (
                ToolReader.Read(CspSettingsFolder.ToolFilePathIn(folder)),
                MenuShortcutReader.Read(CspSettingsFolder.MenuShortcutPathIn(folder))),
            CspProcess.IsRunning,
            plan => writer.Apply(install, folder, plan),
            _log);
        var window = new BaseKeySetupWindow(setup, _notices) { Owner = this };
        window.Loaded += (_, _) => RecordFirstRunSetup();
        _isSetupOpen = true;
        try
        {
            window.ShowDialog();
        }
        finally
        {
            _isSetupOpen = false;
        }
    }

    /// <summary>창이 실제로 뜬 뒤에 남긴다. 저장하지 못하면 이번 실행에서만 다시 열지 않고, 다음 실행에 다시 연다.</summary>
    private void RecordFirstRunSetup()
    {
        if (!_settings.Current.FirstRunSetupDone)
        {
            SaveSettings(_settings.Current with { FirstRunSetupDone = true });
        }
    }
}

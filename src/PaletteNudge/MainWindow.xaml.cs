using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using Microsoft.Win32;
using PaletteNudge.Assign;
using PaletteNudge.Csp;
using PaletteNudge.Features;
using PaletteNudge.Logging;
using PaletteNudge.Notify;
using PaletteNudge.Overlay;
using PaletteNudge.Presets;
using PaletteNudge.QuickSlot;
using PaletteNudge.Relay;
using PaletteNudge.Settings;
using PaletteNudge.Setup;
using PaletteNudge.Shell;
using PaletteNudge.Slots;
using PaletteNudge.Strings;
using PaletteNudge.Theming;
using PaletteNudge.Tools;
using PaletteNudge.Views;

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
    private readonly ToolCatalog _tools;
    private readonly string _backupRoot;
    private readonly OriginalKeys _originalKeys;
    private readonly HotkeyService _hotkeys;
    private readonly SlotListViewModel _slots;
    private readonly SlotAssignViewModel _assign;
    private readonly FeatureDb _featureDb;
    private readonly OverlayViewModel _overlay;
    private readonly OverlayWindow _overlayWindow;
    private readonly OverlaySettingsViewModel _overlaySettings;
    private bool _isCspActive;

    private readonly PresetListViewModel _presets;

    /// <summary>트레이 메뉴의 프리셋 목록이 쓴다.</summary>
    internal PresetListViewModel Presets => _presets;

    /// <summary>트레이 메뉴의 오버레이 켜기/끄기가 같은 값을 바꾼다.</summary>
    internal OverlaySettingsViewModel OverlayOptions => _overlaySettings;
    private readonly FeatureListViewModel _featureList;

    private readonly SettingsStore _settings;
    private readonly ILog _log;
    private readonly NoticeService _notices;
    private readonly Action _startWatching;
    private bool _isSetupOpen;
    private bool _isWatching;
    private bool _isExiting;

    /// <param name="notices">팝업을 띄우는 곳. 없으면 Windows 팝업을 쓴다.</param>
    internal MainWindow(SettingsStore settings, ILog log, LogService? logFiles, NoticeService? notices = null)
    {
        _settings = settings;
        _log = log;
        _notices = notices ?? NoticeService.ForWindows();
        _relay = RelayService.ForWindows(log);
        _relay.GapMs = settings.Current.InterKeyDelayMs;
        _backupRoot = Path.Combine(settings.Folder, "backups");
        _originalKeys = new OriginalKeys(_backupRoot, log);
        _tools = new ToolCatalog(log, _originalKeys.Keep);
        InitializeComponent();
        DataContext = _cspStatus;
        InfoArea.ShowsLogButtons = logFiles is not null;
        if (logFiles is not null)
        {
            InfoArea.OpenLogFolderRequested += (_, _) => FolderOpener.Open(this, logFiles.Folder, _notices);
            InfoArea.ClearLogsRequested += (_, _) => ClearLogs(logFiles);
        }
        CspArea.DetectRequested += async (_, _) => await DetectCspAsync();
        CspArea.SetupRequested += (_, _) => OpenSetup(AutoGroupTable.GroupUuids, withColorKey: true);
        var toolList = new ToolListViewModel(_tools);
        CspArea.ToolInfoArea.DataContext = toolList;
        CspArea.BaseKeyArea.DataContext = new BaseKeyStatusViewModel(_tools);
        CspArea.ReloadToolsRequested += async (_, _) => await _tools.ReloadAsync();
        _featureDb = FeatureDb.Load(Path.Combine(AppContext.BaseDirectory, FeatureDb.FileName));
        if (_featureDb.Problem != "")
        {
            _log.Write("error", new { call = "FeatureDb.Load", type = _featureDb.Problem });
        }

        var withDefaults = PresetDefaults.Apply(PresetStart.Apply(SlotKeyDefaults.Apply(settings.Current)), _featureDb);
        _slots = new SlotListViewModel(withDefaults.Slots, log, withDefaults.QuickSlotKey);
        _tools.UseAppKeys(_slots.AppKeys);
        _slots.Changed += (_, _) => _tools.UseAppKeys(_slots.AppKeys);

        var featureKeys = FeatureKeys.ForWindows(null);
        _featureList = new FeatureListViewModel(_featureDb, featureKeys);
        _slots.UseFeatures(_featureDb, featureKeys);
        _slots.UseTester(new SlotTester(TestSender.ForWindows(_relay), CspProcess.IsRunning, CspProcess.BringForward));
        _presets = new PresetListViewModel(withDefaults.Presets, withDefaults.ActivePreset, _slots, message => _notices.Confirm(this, message));
        // 슬롯과 지금 세트를 한 번에 저장해야 도중에 꺼져도 둘이 달라지지 않는다
        _presets.Changed += (_, _) => SaveSettings(_settings.Current with
        {
            Slots = _slots.ToSettings(),
            QuickSlotKey = _slots.QuickSlotKeyToSettings(),
            Presets = _presets.Saved,
            ActivePreset = _presets.ActiveName,
        });
        InfoArea.ExportPresetsRequested += (_, _) => ExportPresets();
        InfoArea.RestoreKeysRequested += (_, _) => OpenRestore();
        InfoArea.ImportPresetsRequested += (_, _) => ImportPresets();
        InfoArea.ResetSettingsRequested += (_, _) => ResetSettings();
        _assign = new SlotAssignViewModel(_slots, new ItemListViewModel(_slots, toolList, _featureList), _presets);
        SlotArea.DataContext = _assign;
        SlotArea.GoToCspRequested += (_, _) => Pages.SelectedItem = CspPage;
        SlotArea.ReloadToolsRequested += async (_, _) => await _tools.ReloadAsync();
        _slots.BaseKeyRequested += (_, groupUuid) => OpenSetup([groupUuid], withColorKey: false);
        _hotkeys = new HotkeyService(
            (id, key) => NativeMethods.RegisterKey(new WindowInteropHelper(this).Handle, id, key),
            id => NativeMethods.UnregisterKey(new WindowInteropHelper(this).Handle, id));
        var clock = Stopwatch.StartNew();
        var receiver = new SlotKeyReceiver(
            _slots, _hotkeys, NativeMethods.IsMouseButtonDown, _relay.SendAsync, log, () => clock.Elapsed, NativeMethods.IsKeyDown, Task.Delay);
        var watcher = new ActiveWindowWatcher(ActiveWindow.IsCsp);
        watcher.Changed += receiver.SetCspActive;
        watcher.Changed += TrayStatus.SetCspActive;
        Closed += (_, _) => watcher.Stop();
        _overlay = new OverlayViewModel(_slots, settings.Current.Overlay, Task.Delay);
        _overlayWindow = new OverlayWindow(_overlay);
        _overlayWindow.Moved += position => ChangeOverlay(_settings.Current.Overlay with { Position = position });
        _overlayWindow.TurnOffRequested += (_, _) => ChangeOverlay(_settings.Current.Overlay with { Enabled = false });
        _overlayWindow.OpenSettingsRequested += (_, _) => BringToFront();
        _overlaySettings = new OverlaySettingsViewModel(settings.Current.Overlay);
        _overlaySettings.Changed += ChangeOverlay;
        OverlayArea.DataContext = _overlaySettings;
        var themes = new ThemeSettingsViewModel(Theme.Find(settings.Current.Theme));
        themes.Changed += ChangeTheme;
        OverlayArea.ThemeArea.DataContext = themes;
        receiver.Sent += async number => await _overlay.FlashAsync(number);
        watcher.Changed += isActive =>
        {
            _isCspActive = isActive;
            UpdateOverlay();
        };
        Closed += (_, _) => _overlayWindow.Close();
        var quickSlotWindow = new QuickSlotWindow();
        var probes = new QuickSlotProbes(ActiveWindow.IsCsp, NativeMethods.IsKeyDown, NativeMethods.IsMouseButtonDown, NativeMethods.GetCursorPosition);
        var quickSlot = new QuickSlotService(
            _slots,
            _presets,
            _hotkeys,
            quickSlotWindow,
            probes,
            new ColorPickService(
                () => _slots.FindFeatureKeys(ColorPickService.FeatureId), probes, _relay.SendAsync, NativeMethods.Click, Task.Delay, log),
            _relay.SendAsync,
            log,
            () => clock.Elapsed,
            Task.Delay);
        quickSlot.EmptyClicked += ShowSlot;
        quickSlot.Sent += async number => await _overlay.FlashAsync(number);
        Closed += (_, _) => quickSlotWindow.Close();
        var quickSlotSize = new QuickSlotSizeViewModel(settings.Current.QuickSlotScale);
        OverlayArea.SizeArea.DataContext = quickSlotSize;
        quickSlotSize.Changed += percent =>
        {
            SaveSettings(_settings.Current with { QuickSlotScale = percent });
            UseQuickSlotSize(percent);
        };
        UseQuickSlotSize(quickSlotSize.Percent);
        OverlayArea.Preview.UseOverlay(_overlay);
        _slots.Changed += (_, _) => ShowPreview();
        _presets.Changed += (_, _) => ShowPreview();
        ShowPreview();

        void UseQuickSlotSize(int percent)
        {
            quickSlotWindow.Percent = percent;
            OverlayArea.Preview.ShowSize(percent);
        }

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
        _cspStatus.PropertyChanged += (_, _) => _slots.UseCspMissing(_cspStatus.IsNotFound);
        // 찾다가 오류가 나면 앞서 찾은 설치가 남아 있어도 확인하지 못한 것이므로 주의로 보인다
        _cspStatus.PropertyChanged += (_, _) => TrayStatus.SetCspFound(
            _cspStatus.CanDetect ? _cspStatus.Install is not null && !_cspStatus.HasDetectFailed : null);
        _tools.Changed += (_, _) =>
        {
            UpdateSlotLinks();
            UpdateSetupButton();
            OpenSetupOnFirstRun();
        };
        UpdateSetupButton();

        var toolFileTimer = new DispatcherTimer { Interval = ToolFileCheckInterval };
        toolFileTimer.Tick += async (_, _) =>
        {
            await DetectNewFolderAsync();
            await _tools.ReloadIfChangedAsync();
        };
        Closed += (_, _) => toolFileTimer.Stop();

        var permissionTimer = new DispatcherTimer { Interval = PermissionCheckInterval };
        permissionTimer.Tick += async (_, _) => await CheckPermissionAsync();
        Closed += (_, _) => permissionTimer.Stop();

        // 창을 띄우지 않고 트레이에서만 시작해도 슬롯 키와 감지가 동작해야 한다(FR-020, main-app design 4.1절)
        _startWatching = () =>
        {
            watcher.Start();
            _ = DetectCspAsync();
            toolFileTimer.Start();
            permissionTimer.Start();
            // 설정 창을 먼저 띄우고 나서 그린다
            Dispatcher.BeginInvoke(quickSlotWindow.Prepare, DispatcherPriority.ApplicationIdle);
        };
        Loaded += (_, _) => StartWatching();
    }

    /// <summary>설정을 초기화해 앱을 다시 시작해야 한다(FR-055).</summary>
    internal event EventHandler? RestartRequested;

    /// <summary>슬롯 키를 Windows에 등록하는 곳. 이 창의 핸들로 등록한다.</summary>
    internal HotkeyService Hotkeys => _hotkeys;

    /// <summary>트레이 아이콘의 상태(FR-022).</summary>
    internal TrayStatusViewModel TrayStatus { get; } = new();

    /// <summary>창을 닫으면 끝내지 않고 숨긴다. 트레이에 상주하는 앱에서 켠다(FR-020).</summary>
    internal bool HidesOnClose { get; init; }

    /// <summary>창을 띄우지 않고 슬롯 키 받기, CSP 감지, 도구 파일과 권한 확인을 시작한다. 여러 번 불러도 한 번만 시작한다.</summary>
    internal void StartWatching()
    {
        if (_isWatching)
        {
            return;
        }

        // 슬롯 키는 이 창의 핸들로 등록하므로, 창을 띄우기 전에 핸들을 만든다
        new WindowInteropHelper(this).EnsureHandle();
        _startWatching();
        // 시작을 마친 뒤에 표시해서, 도중에 실패하면 다음 호출(창 열기 등)에서 다시 시작한다
        _isWatching = true;
    }

    /// <summary>슬롯 키 등록을 풀고 창을 닫는다. 트레이의 "종료"에서 부른다(FR-020).</summary>
    internal void Exit()
    {
        _isExiting = true;
        Close();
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

    /// <summary>설정 창을 앞으로 가져와 슬롯 영역에서 그 칸을 고른 상태로 보인다(ui-ux FR-042).</summary>
    /// <param name="number">슬롯 번호(1~8).</param>
    internal void ShowSlot(int number)
    {
        Pages.SelectedItem = SlotPage;
        _assign.SelectedSlot = _slots.Slots[number - 1];
        BringToFront();
    }

    /// <summary>표시 이름은 칸을 벗어날 때 저장하므로, 입력하던 채로 창을 닫아도 남긴다.</summary>
    protected override void OnClosing(CancelEventArgs e)
    {
        (Keyboard.FocusedElement as TextBox)?.GetBindingExpression(TextBox.TextProperty)?.UpdateSource();
        base.OnClosing(e);
        if (HidesOnClose && !_isExiting)
        {
            // 창만 숨기고 트레이에 남아 슬롯 키를 계속 처리한다(FR-020)
            e.Cancel = true;
            Hide();
            return;
        }

        if (!e.Cancel)
        {
            // 창 핸들이 없어지기 전에 슬롯 키 등록을 푼다. 끝난 뒤에는 키가 CSP로 그대로 간다
            _hotkeys.SetActive(false);
        }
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

    internal void ShowPermissionNotice(bool blocksKeys)
    {
        PermissionNotice.Text = blocksKeys ? Ui.Get("app.cspElevated") : "";
        TrayStatus.SetKeysBlocked(blocksKeys);
    }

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
            // 단축키 파일을 읽지 못했으면 CSP 기본 단축키로 보내고 그렇다고 알린다
            var featureKeys = FeatureKeys.ForWindows(isRead ? _tools.MenuShortcuts : null);
            _featureList.UseKeys(featureKeys);
            _slots.UseFeatures(_featureDb, featureKeys);
        }
    }

    private void SaveManualPaths()
    {
        var csp = new CspSettings { ExePath = _cspStatus.ManualExePath, SettingsDir = _cspStatus.ManualFolder };
        SaveSettings(_settings.Current with { Csp = csp });
    }

    /// <summary>오버레이 설정을 바로 반영하고 저장한다(ui-ux FR-045).</summary>
    private void ChangeOverlay(OverlaySettings overlay)
    {
        SaveSettings(_settings.Current with { Overlay = overlay });
        _overlay.UseSettings(overlay);
        _overlaySettings.Use(overlay);
        if (overlay.Position is null)
        {
            // 위치를 초기화했다. 크기가 그대로면 창 크기가 바뀌지 않아 직접 옮긴다
            _overlayWindow.Place();
        }

        UpdateOverlay();
    }

    /// <summary>고른 테마를 열려 있는 모든 창에 바로 반영하고 저장한다(app-ui FR-056).</summary>
    private void ChangeTheme(Theme theme)
    {
        SaveSettings(_settings.Current with { Theme = theme.Id });
        if (Application.Current is { } app)
        {
            ThemeResources.Apply(app.Resources, theme);
        }
    }

    private void ShowPreview() =>
        OverlayArea.Preview.ShowSlots([.. _slots.Slots.Select(QuickSlotTarget.Of)], new QuickSlotSets(_presets.Names, _presets.ActiveName));

    /// <summary>오버레이는 켜져 있고 CSP가 활성 창일 때만 보인다(mapping-overlay FR-009).</summary>
    private void UpdateOverlay()
    {
        if (_isCspActive && _overlay.IsEnabled)
        {
            _overlayWindow.Show();
        }
        else
        {
            _overlayWindow.Hide();
        }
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

    /// <summary>CSP를 처음 실행해 설정 폴더가 생기면, 사용자가 "다시 찾기"를 누르지 않아도 이어서 찾는다(FR-018).</summary>
    private async Task DetectNewFolderAsync()
    {
        if (!_cspStatus.IsWaitingForFolder)
        {
            return;
        }

        var manualFolder = _cspStatus.ManualFolder;
        var folders = await Task.Run(() => _settingsLocator.FindFolders(manualFolder));
        // 기다리는 사이 사용자가 직접 찾았을 수 있다
        if (folders is [{ ToolFile: ToolFileState.Supported }, ..] && _cspStatus.IsWaitingForFolder)
        {
            await DetectCspAsync();
        }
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
        ({ Install.IsSupportedVersion: false }, _) => Ui.Get("setup.blocked.version"),
        ({ CanReadTools: false }, _) or (_, { HasFailed: true }) or (_, { LastReadAt: null }) => Ui.Get("tools.notRead"),
        _ => "",
    };

    private void UpdateSetupButton()
    {
        var problem = FindSetupProblem();
        CspArea.SetupButton.IsEnabled = problem == "";
        CspArea.SetupButton.ToolTip = problem == "" ? Ui.Get("csp.setupTip") : problem;
        InfoArea.RestoreKeysButton.IsEnabled = problem == "";
        InfoArea.RestoreKeysButton.ToolTip = problem == "" ? null : problem;
    }

    private void ExportPresets()
    {
        var dialog = new SaveFileDialog
        {
            Title = Ui.Get("info.exportPresets"),
            Filter = Ui.Get("presetFile.filter"),
            FileName = Ui.Get("presetFile.name"),
            DefaultExt = ".json",
        };
        if (dialog.ShowDialog(this) == true)
        {
            ExportPresets(dialog.FileName);
        }
    }

    /// <summary>모든 세트를 파일로 내보내고 결과를 정보 영역에 보인다(settings-storage FR-015).</summary>
    internal void ExportPresets(string path)
    {
        try
        {
            PresetFile.Write(path, _presets.Saved);
            InfoArea.PresetStatusText.Text = Ui.Format("presetFile.exported", _presets.Saved.Count);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            InfoArea.PresetStatusText.Text = Ui.Get("presetFile.writeFailed");
            _log.WriteError("PresetFile.Write", e);
        }
    }

    private void ImportPresets()
    {
        var dialog = new OpenFileDialog { Title = Ui.Get("info.importPresets"), Filter = Ui.Get("presetFile.filter") };
        if (dialog.ShowDialog(this) == true)
        {
            ImportPresets(dialog.FileName, choice => new PresetImportWindow(choice) { Owner = this }.ShowDialog() == true);
        }
    }

    /// <summary>파일에서 사용자가 고른 세트만 더하고 결과를 정보 영역에 보인다(settings-storage FR-015).</summary>
    /// <param name="choose">가져올 세트를 고르게 하고, 가져오기를 눌렀는지 돌려준다.</param>
    internal void ImportPresets(string path, Func<PresetImportViewModel, bool> choose)
    {
        InfoArea.PresetStatusText.Text = "";
        var file = PresetFile.Read(path);
        if (file.Problem != "")
        {
            InfoArea.PresetStatusText.Text = file.Problem;
            return;
        }

        var choice = new PresetImportViewModel(file.Presets, _presets.Room);
        if (choose(choice))
        {
            InfoArea.PresetStatusText.Text = Ui.Format("presetFile.imported", _presets.Import(choice.Selected));
        }
    }

    /// <summary>확인을 받은 뒤 로그 파일을 모두 지우고 결과를 정보 영역에 보인다(FR-049).</summary>
    private void ClearLogs(LogService logFiles)
    {
        if (_notices.Confirm(this, Ui.Get("info.clearLogsConfirm")))
        {
            InfoArea.LogStatusText.Text = logFiles.Clear() ? Ui.Get("info.clearLogsDone") : Ui.Get("info.clearLogsFailed");
        }
    }

    /// <summary>확인을 받은 뒤 앱 설정을 처음 상태로 되돌리고 다시 시작한다. 되돌리지 못하면 다시 시작하지 않는다(FR-055).</summary>
    private void ResetSettings()
    {
        InfoArea.ResetStatusText.Text = "";
        if (!_notices.Confirm(this, Ui.Format("info.resetSettingsConfirm", _settings.Folder)))
        {
            return;
        }

        if (!_settings.TryReset())
        {
            InfoArea.ResetStatusText.Text = Ui.Get("info.resetSettingsFailed");
            _log.Write("error", new { call = "SettingsStore.TryReset" });
            return;
        }

        RestartRequested?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>첫 실행에서 CSP를 찾고 도구를 읽으면 첫 설정 도움 화면을 한 번만 연다(FR-031).</summary>
    private void OpenSetupOnFirstRun()
    {
        // CSP를 처음 실행하는 중에는 메뉴 단축키 파일이 아직 없을 수 있다. 생기면 다시 읽고 연다
        if (!IsLoaded || _settings.Current.FirstRunSetupDone || FindSetupProblem() != "" || _tools.MenuKeys is null)
        {
            return;
        }

        // 읽기를 알리는 도중에 창을 띄우면 읽은 쪽이 창을 닫을 때까지 멈춘다
        Dispatcher.BeginInvoke(() =>
        {
            // 기다리는 사이 다시 읽어 두 번 예약되었을 수 있다
            if (!_settings.Current.FirstRunSetupDone)
            {
                OpenSetup(AutoGroupTable.GroupUuids, withColorKey: true, skipsIfDone: true);
            }
        });
    }

    /// <param name="groupUuids">기준 키를 지정할 그룹. 첫 설정 도움은 자동 등록 그룹, 남은 기준 키는 연결한 서브툴의 그룹 하나다.</param>
    /// <param name="withColorKey">화면색 추출 단축키도 지정하는지. 그룹 하나만 지정할 때는 지정하지 않는다.</param>
    /// <param name="skipsIfDone">고칠 것이 없으면 화면을 열지 않고 첫 설정을 마친 것으로 남기는지.</param>
    private void OpenSetup(IReadOnlyList<string> groupUuids, bool withColorKey, bool skipsIfDone = false)
    {
        if (_isSetupOpen || FindSetupProblem() != "" || _cspStatus is not { Install: { } install, SelectedFolder.FolderPath: { } folder })
        {
            return;
        }

        var writer = CreateWriter();
        var setup = new BaseKeySetupViewModel(
            new SetupSource(_tools.Result, _tools.MenuKeys, withColorKey ? _tools.ColorKey : null, _slots.AppKeys),
            groupUuids,
            () => new SetupSource(
                ToolReader.Read(CspSettingsFolder.ToolFilePathIn(folder)),
                MenuShortcutReader.Read(CspSettingsFolder.MenuShortcutPathIn(folder)),
                withColorKey ? ColorPickKey.Read(CspSettingsFolder.MenuShortcutPathIn(folder)) : null,
                _slots.AppKeys),
            CspProcess.IsRunning,
            plan => writer.Apply(install, folder, plan),
            _log);
        if (skipsIfDone && setup.IsAlreadyDone)
        {
            RecordFirstRunSetup();
            return;
        }

        ShowKeyEdit(setup, RecordFirstRunSetup);
    }

    /// <summary>CSP의 단축키를 앱을 처음 실행했을 때의 값으로 되돌리는 창을 연다(settings-storage FR-015).</summary>
    private void OpenRestore()
    {
        if (_isSetupOpen || FindSetupProblem() != "" || _cspStatus is not { Install: { } install, SelectedFolder.FolderPath: { } folder })
        {
            return;
        }

        var writer = CreateWriter();
        var restore = new KeyRestoreViewModel(
            () => KeyRestorePlan.Create(_originalKeys, folder),
            CspProcess.IsRunning,
            plan => writer.Restore(install, folder, plan),
            _log);
        InfoArea.RestoreStatusText.Text = restore.FindNothingToRestore(_tools.Result);
        if (InfoArea.RestoreStatusText.Text == "")
        {
            ShowKeyEdit(restore);
        }
    }

    private ToolWriter CreateWriter() => new(_backupRoot, CspProcess.IsRunning, _log);

    private void ShowKeyEdit(KeyEditViewModel setup, Action? shown = null)
    {
        // 트레이에만 있는 동안에는 첫 설정 도움 화면의 주인 창부터 보인다
        if (!IsVisible)
        {
            BringToFront();
        }

        var window = new BaseKeySetupWindow(setup, _notices) { Owner = this };
        window.Loaded += (_, _) => shown?.Invoke();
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

    /// <summary>창이 실제로 뜬 뒤나 고칠 것이 없어 열지 않았을 때 남긴다. 저장하지 못하면 이번 실행에서만 다시 열지 않고, 다음 실행에 다시 연다.</summary>
    private void RecordFirstRunSetup()
    {
        if (!_settings.Current.FirstRunSetupDone)
        {
            SaveSettings(_settings.Current with { FirstRunSetupDone = true });
        }
    }
}

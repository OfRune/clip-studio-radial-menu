using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using PaletteNudge.Logging;
using PaletteNudge.Notify;
using PaletteNudge.Settings;
using PaletteNudge.Shell;
using PaletteNudge.Strings;
using PaletteNudge.Theming;

namespace PaletteNudge;

public partial class App : Application
{
    private SingleInstance? _instance;
    private ILog? _log;
    private TrayHost? _tray;
    private bool _restarts;

    /// <summary>로그를 빼려면 여기에서 만드는 로그만 바꾸면 된다(FR-049, main-app design 3.1절).</summary>
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        _instance = SingleInstance.ForCurrentUser();
        if (!_instance.IsFirst)
        {
            // 슬롯 키를 등록하거나 설정과 로그를 건드리기 전에 끝내, 실행 중인 앱의 동작을 바꾸지 않는다(FR-032)
            _instance.RequestShow();
            Shutdown();
            return;
        }

        // 로그 기능을 빼려면 이 줄을 NullLog.Instance로 바꾼다(design 3.1절)
        _log = LogService.ForCurrentUser();
        Ui.Table = StringTable.Load(Path.Combine(AppContext.BaseDirectory, StringTable.FileName));
        if (Ui.Table.Problem != "")
        {
            _log.Write("error", new { call = "StringTable.Load", type = Ui.Table.Problem });
        }

        // 두 색 테마에 맞춰 모든 창의 제목 표시줄도 어둡게 한다(main-app 설계 6.6절)
        EventManager.RegisterClassHandler(typeof(Window), FrameworkElement.LoadedEvent, new RoutedEventHandler((sender, _) => NativeMethods.UseDarkTitleBar((Window)sender)));

        // 설정 창을 닫아도 트레이에 남고, 트레이의 "종료"로만 끝낸다(FR-020)
        ShutdownMode = ShutdownMode.OnExplicitShutdown;
        var settings = SettingsStore.ForCurrentUser();
        ThemeResources.Apply(Resources, Theme.Find(settings.Current.Theme));
        (var window, _tray) = OpenShell(settings, _log, _log as LogService, Shutdown);
        window.RestartRequested += (_, _) =>
        {
            _restarts = true;
            window.Exit();
            Shutdown();
        };
        _instance.Listen(() => window.Dispatcher.BeginInvoke(window.BringToFront));
    }

    /// <summary>설정 창과 트레이 아이콘을 만들고 설정 창을 연다. 트레이의 "종료"는 창을 닫고 <paramref name="shutdown"/>을 부른다.</summary>
    internal static (MainWindow Window, TrayHost Tray) OpenShell(SettingsStore settings, ILog log, LogService? logFiles, Action shutdown)
    {
        var window = new MainWindow(settings, log, logFiles) { HidesOnClose = true };
        var tray = new TrayHost(window.TrayStatus, window.Presets, window.OverlayOptions, window.BringToFront, () =>
        {
            window.Exit();
            shutdown();
        });
        // 당분간 실행할 때마다 설정 창을 연다(main-app design 8.1절 D20). 트레이 아이콘이 숨은 영역에 들어가면 실행됐는지 알 수 없다
        window.Show();
        return (window, tray);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _tray?.Dispose();
        (_log as IDisposable)?.Dispose();
        _instance?.Dispose();
        if (_restarts)
        {
            Restart();
        }

        base.OnExit(e);
    }

    /// <summary>앱을 새로 시작한다. 뮤텍스를 놓은 뒤에 불러야 새 앱이 이미 실행 중인 것으로 보고 끝나지 않는다(FR-032).</summary>
    private static void Restart()
    {
        try
        {
            using var started = Process.Start(Environment.ProcessPath!);
        }
        catch (Win32Exception)
        {
            NoticeService.ForWindows().Alert(null, Ui.Get("app.restartFailed"));
        }
    }
}

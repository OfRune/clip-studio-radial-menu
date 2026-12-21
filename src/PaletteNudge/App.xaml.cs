using System.IO;
using System.Windows;
using PaletteNudge.Logging;
using PaletteNudge.Settings;
using PaletteNudge.Shell;
using PaletteNudge.Strings;

namespace PaletteNudge;

public partial class App : Application
{
    private SingleInstance? _instance;
    private ILog? _log;
    private TrayHost? _tray;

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

        // 설정 창을 닫아도 트레이에 남고, 트레이의 "종료"로만 끝낸다(FR-020)
        ShutdownMode = ShutdownMode.OnExplicitShutdown;
        var window = new MainWindow(SettingsStore.ForCurrentUser(), _log, _log as LogService) { HidesOnClose = true };
        _tray = new TrayHost(window.TrayStatus, window.BringToFront, () =>
        {
            window.Exit();
            Shutdown();
        });
        _instance.Listen(() => window.Dispatcher.BeginInvoke(window.BringToFront));
        if (window.OpensAtStart)
        {
            window.Show();
        }
        else
        {
            window.StartWatching();
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _tray?.Dispose();
        (_log as IDisposable)?.Dispose();
        _instance?.Dispose();
        base.OnExit(e);
    }
}

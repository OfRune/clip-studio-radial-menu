using System.Windows;
using PaletteNudge.Logging;
using PaletteNudge.Settings;

namespace PaletteNudge;

public partial class App : Application
{
    private LogService? _log;

    /// <summary>로그를 빼려면 여기에서 만드는 로그만 바꾸면 된다(FR-049, main-app design 3.1절).</summary>
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        _log = LogService.ForCurrentUser();
        new MainWindow(SettingsStore.ForCurrentUser(), _log, _log.Folder).Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _log?.Dispose();
        base.OnExit(e);
    }
}

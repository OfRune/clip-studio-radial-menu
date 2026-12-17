using System.Windows;
using PaletteNudge.Logging;
using PaletteNudge.Settings;

namespace PaletteNudge;

public partial class App : Application
{
    private readonly LogService _log = LogService.ForCurrentUser();

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        new MainWindow(SettingsStore.ForCurrentUser(), _log).Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _log.Dispose();
        base.OnExit(e);
    }
}

using System.Windows;
using PaletteNudge.Logging;
using PaletteNudge.Settings;

namespace PaletteNudge;

public partial class App : Application
{
    private readonly ActionLog _log = ActionLog.ForCurrentUser();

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

using System.Windows;
using PaletteNudge.Settings;

namespace PaletteNudge;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        new MainWindow(SettingsStore.ForCurrentUser()).Show();
    }
}

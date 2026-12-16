using System.Windows;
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
        var (install, folders) = await Task.Run(() => (_cspLocator.FindInstall(), _settingsLocator.FindFolders()));
        _cspStatus.Show(install, folders);
    }
}

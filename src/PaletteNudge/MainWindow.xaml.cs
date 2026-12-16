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
        var (installs, folders) = await Task.Run(() => (_cspLocator.FindInstalls(), _settingsLocator.FindFolders()));
        _cspStatus.Show(installs, folders);
    }
}

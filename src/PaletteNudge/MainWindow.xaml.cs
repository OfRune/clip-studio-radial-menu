using System.Windows;
using PaletteNudge.Csp;

namespace PaletteNudge;

public partial class MainWindow : Window
{
    private readonly CspLocator _cspLocator = new(new WindowsCspInstallClues());
    private readonly CspStatusViewModel _cspStatus = new();

    public MainWindow()
    {
        InitializeComponent();
        DataContext = _cspStatus;
        Loaded += async (_, _) => _cspStatus.Show(await Task.Run(_cspLocator.FindInstalls));
    }
}

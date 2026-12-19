using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using PaletteNudge.Notify;

namespace PaletteNudge.Setup;

/// <summary>기준 키를 지정하는 창(FR-046).</summary>
public partial class BaseKeySetupWindow : Window
{
    private static readonly TimeSpan CspCheckInterval = TimeSpan.FromSeconds(1);

    private readonly BaseKeySetupViewModel _setup;
    private readonly NoticeService _notices;

    internal BaseKeySetupWindow(BaseKeySetupViewModel setup, NoticeService notices)
    {
        (_setup, _notices) = (setup, notices);
        InitializeComponent();
        DataContext = setup;

        var timer = new DispatcherTimer { Interval = CspCheckInterval };
        timer.Tick += async (_, _) => await setup.ApplyIfCspExitedAsync();
        Loaded += (_, _) => timer.Start();
        Closed += (_, _) => timer.Stop();
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        // 고치는 중에 닫으면 결과와 백업 위치를 알릴 수 없다
        e.Cancel = !_setup.CanClose;
        base.OnClosing(e);
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            Close();
        }
    }

    private void OnNextClick(object sender, RoutedEventArgs e) => _setup.GoToConfirm();

    private void OnBackClick(object sender, RoutedEventArgs e) => _setup.GoBackToChoose();

    private void OnExcludeClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: PlanRow row })
        {
            _setup.Exclude(row.GroupUuid);
        }
    }

    private async void OnConfirmClick(object sender, RoutedEventArgs e) => await _setup.ConfirmAsync();

    private async void OnRetryClick(object sender, RoutedEventArgs e) => await _setup.RetryAsync();

    private void OnCloseClick(object sender, RoutedEventArgs e) => Close();

    private void OnOpenBackupClick(object sender, RoutedEventArgs e)
    {
        if (_setup.BackupFolder is { } folder)
        {
            FolderOpener.Open(this, folder, _notices);
        }
    }
}

using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using PaletteNudge.Notify;

namespace PaletteNudge.Setup;

/// <summary>CSP의 단축키를 고치는 창. 첫 설정 도움(FR-046)과 처음 상태로 복원(FR-015)이 함께 쓴다.</summary>
public partial class BaseKeySetupWindow : Window
{
    private static readonly TimeSpan CspCheckInterval = TimeSpan.FromSeconds(1);

    private readonly KeyEditViewModel _setup;
    private readonly NoticeService _notices;

    internal BaseKeySetupWindow(KeyEditViewModel setup, NoticeService notices)
    {
        (_setup, _notices) = (setup, notices);
        InitializeComponent();
        DataContext = setup;

        var timer = new DispatcherTimer { Interval = CspCheckInterval };
        timer.Tick += async (_, _) =>
        {
            await setup.RefreshAsync();
            await setup.ApplyIfCspExitedAsync();
        };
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

    private void OnExcludeClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: PlanRow row } && _setup is BaseKeySetupViewModel setup)
        {
            setup.Exclude(row.GroupUuid);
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

using System.Windows;
using System.Windows.Controls;
using PaletteNudge.Strings;

namespace PaletteNudge.Views;

/// <summary>"정보" 영역: 앱 버전, 앱이 받는 키 설명, 트레이 아이콘 고정 안내, 세트 내보내기와 가져오기, CSP 단축키 복원(FR-015), 앱 설정 초기화(FR-055), 로그 폴더 열기와 지우기(FR-033).</summary>
public partial class InfoView : UserControl
{
    public InfoView()
    {
        InitializeComponent();
        VersionText.Text = Ui.Format("info.version", typeof(InfoView).Assembly.GetName().Version?.ToString(3) ?? "");
    }

    public event EventHandler? ExportPresetsRequested;

    public event EventHandler? ImportPresetsRequested;

    public event EventHandler? RestoreKeysRequested;

    public event EventHandler? ResetSettingsRequested;

    public event EventHandler? OpenLogFolderRequested;

    public event EventHandler? ClearLogsRequested;

    /// <summary>로그 기능을 뺐으면(NullLog) 로그 버튼을 숨긴다.</summary>
    public bool ShowsLogButtons
    {
        get => LogButtons.Visibility == Visibility.Visible;
        set => LogButtons.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnExportPresetsClick(object sender, RoutedEventArgs e) => ExportPresetsRequested?.Invoke(this, EventArgs.Empty);

    private void OnImportPresetsClick(object sender, RoutedEventArgs e) => ImportPresetsRequested?.Invoke(this, EventArgs.Empty);

    private void OnRestoreKeysClick(object sender, RoutedEventArgs e) => RestoreKeysRequested?.Invoke(this, EventArgs.Empty);

    private void OnResetSettingsClick(object sender, RoutedEventArgs e) => ResetSettingsRequested?.Invoke(this, EventArgs.Empty);

    private void OnOpenLogFolderClick(object sender, RoutedEventArgs e) => OpenLogFolderRequested?.Invoke(this, EventArgs.Empty);

    private void OnClearLogsClick(object sender, RoutedEventArgs e) => ClearLogsRequested?.Invoke(this, EventArgs.Empty);
}

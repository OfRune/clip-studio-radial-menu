using System.ComponentModel;

namespace PaletteNudge.Csp;

/// <summary>상태 영역에 보이는 CSP 감지 결과.</summary>
internal sealed class CspStatusViewModel : INotifyPropertyChanged
{
    private CspInstall? _selected;
    private CspSettingsFolder? _selectedFolder;
    private bool _searched;

    public event PropertyChangedEventHandler? PropertyChanged;

    public IReadOnlyList<CspInstall> Installs { get; private set; } = [];

    /// <summary>사용할 CSP. 여러 개를 찾았으면 사용자가 바꿀 수 있다.</summary>
    public CspInstall? Selected
    {
        get => _selected;
        set
        {
            _selected = value;
            NotifyAll();
        }
    }

    public bool HasChoice => Installs.Count > 1;

    public string PathText => (_searched, Selected) switch
    {
        (false, _) => "CSP를 찾는 중입니다",
        (_, null) => "CSP를 찾지 못했습니다",
        (_, { } install) => install.ExePath,
    };

    public string VersionText => Selected switch
    {
        null => "-",
        { Version: null } => "확인하지 못함",
        { Version: { } version } => version.ToString(),
    };

    public string WarningText => Selected is { IsVerifiedVersion: false } ? "지원이 확인되지 않은 버전입니다" : "";

    public IReadOnlyList<CspSettingsFolder> Folders { get; private set; } = [];

    /// <summary>사용할 설정 폴더. 최근에 수정된 것이 기본이고, 여러 개면 사용자가 바꿀 수 있다.</summary>
    public CspSettingsFolder? SelectedFolder
    {
        get => _selectedFolder;
        set
        {
            _selectedFolder = value;
            NotifyAll();
        }
    }

    public bool HasFolderChoice => Folders.Count > 1;

    /// <summary>도구 파일을 읽는 기능을 쓸 수 있는지. 버전이 아니라 파일 구조로 판단한다.</summary>
    public bool CanReadTools => SelectedFolder is { ToolFile: ToolFileState.Supported };

    public string FolderText => (_searched, SelectedFolder) switch
    {
        (false, _) => "-",
        (_, null) => "CSP 설정 폴더를 찾지 못했습니다",
        (_, { } folder) => folder.FolderPath,
    };

    public string FolderWarningText => SelectedFolder?.ToolFile switch
    {
        ToolFileState.Unsupported => "지원하지 않는 구조입니다",
        ToolFileState.Unreadable => "도구 파일을 읽지 못했습니다",
        _ => "",
    };

    public string PresetText => Selected switch
    {
        null => "-",
        { PresetFiles.Count: 0 } => "찾지 못했습니다",
        { } install => $"{install.PresetFiles.Count}개 찾음",
    };

    public void Show(IReadOnlyList<CspInstall> installs, IReadOnlyList<CspSettingsFolder> folders)
    {
        _searched = true;
        Folders = folders;
        SelectedFolder = folders.Count > 0 ? folders[0] : null;
        Installs = installs;
        Selected = installs.Count > 0 ? installs[0] : null;
    }

    // 이름이 비어 있으면 모든 속성이 바뀐 것으로 본다
    private void NotifyAll() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
}

using System.ComponentModel;
using System.IO;
using PaletteNudge.Strings;

namespace PaletteNudge.Csp;

/// <summary>상태 영역에 보이는 CSP 감지 결과.</summary>
internal sealed class CspStatusViewModel : INotifyPropertyChanged
{
    private CspSettingsFolder? _selectedFolder;
    private bool _searched;
    private bool _isDetecting;

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>사용자가 직접 지정을 바꾸거나 취소했다.</summary>
    public event EventHandler? ManualChanged;

    /// <summary>찾은 CSP. 없으면 null.</summary>
    public CspInstall? Install { get; private set; }

    /// <summary>마지막 찾기가 오류로 끝났는지. 오류가 나도 앞서 찾은 결과는 남으므로 따로 알린다.</summary>
    public bool HasDetectFailed { get; private set; }

    /// <summary>찾기를 마쳤는데 CSP가 없는지. 찾는 중이면 앞선 결과를 쓴다.</summary>
    public bool IsNotFound => _searched && Install is null;

    /// <summary>CSP의 도구를 읽을 수 있게 연결되었는지.</summary>
    public bool IsConnected => Install is not null && CanReadTools;

    /// <summary>카드 맨 위에 크게 보일 상태.</summary>
    public string TitleText => (_searched, Install) switch
    {
        (false, _) => Ui.Get("csp.detecting"),
        (_, null) => Ui.Get("csp.notFound"),
        _ => IsConnected ? Ui.Get("csp.connected") : Ui.Get("csp.folderNeeded"),
    };

    public string PathText => (_searched, Install) switch
    {
        (false, _) => Ui.Get("csp.detecting"),
        (_, null) => Ui.Get("csp.notFound"),
        (_, { } install) => install.ExePath,
    };

    public string VersionText => Install switch
    {
        null => "-",
        { Version: null } => Ui.Get("csp.versionUnknown"),
        { Version: { } version } => version.ToString(),
    };

    public string WarningText => (_searched, Install) switch
    {
        (true, null) => Ui.Get("csp.pickExe"),
        (_, { IsSupportedVersion: false }) => Ui.Get("csp.unverifiedVersion"),
        _ => "",
    };

    /// <summary>사용자가 직접 지정한 실행 파일. 지정하지 않았으면 null.</summary>
    public string? ManualExePath { get; private set; }

    /// <summary>사용자가 직접 지정하거나 목록에서 고른 설정 폴더. 지정하지 않았으면 null.</summary>
    public string? ManualFolder { get; private set; }

    /// <summary>직접 지정한 실행 파일을 쓸 수 없는 이유.</summary>
    public string ExeErrorText { get; private set; } = "";

    /// <summary>직접 지정한 설정 폴더를 쓸 수 없는 이유.</summary>
    public string FolderErrorText { get; private set; } = "";

    /// <summary>찾는 동안에는 다시 찾거나 직접 지정할 수 없다.</summary>
    public bool CanDetect => !_isDetecting;

    /// <summary>취소할 직접 지정이 있는지.</summary>
    public bool CanClearManual => CanDetect && (ManualExePath is not null || ManualFolder is not null);

    public IReadOnlyList<CspSettingsFolder> Folders { get; private set; } = [];

    /// <summary>사용할 설정 폴더. 최근에 수정된 것이 기본이고, 여러 개면 사용자가 바꿀 수 있다.</summary>
    public CspSettingsFolder? SelectedFolder
    {
        get => _selectedFolder;
        set
        {
            // 목록이 바뀌는 순간 콤보박스가 null을 보내는 것은 사용자의 선택이 아니다
            if (value is null || value == _selectedFolder)
            {
                return;
            }

            _selectedFolder = value;
            ManualFolder = value.FolderPath;
            FolderErrorText = "";
            NotifyAll();
            ManualChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public bool HasFolderChoice => Folders.Count > 1;

    /// <summary>도구 파일을 읽는 기능을 쓸 수 있는지. 버전이 아니라 파일 구조로 판단한다.</summary>
    public bool CanReadTools => SelectedFolder is { ToolFile: ToolFileState.Supported };

    /// <summary>
    /// CSP는 찾았는데 도구 파일을 읽을 수 없어 설정 폴더가 생기기를 기다려야 하는지.
    /// 새로 설치한 CSP는 한 번 실행해야 설정 폴더를 만든다.
    /// </summary>
    public bool IsWaitingForFolder => CanDetect && Install is not null && !CanReadTools;

    public string FolderText => (_searched, SelectedFolder) switch
    {
        (false, _) => "-",
        (_, null) => Install is null ? Ui.Get("csp.folderNotFound") : Ui.Get("csp.folderNotMade"),
        (_, { } folder) => folder.FolderPath,
    };

    public string FolderWarningText => SelectedFolder?.ToolFile switch
    {
        ToolFileState.Unsupported => Ui.Get("csp.toolFileUnsupported"),
        ToolFileState.Unreadable => Ui.Get("csp.toolFileUnreadable"),
        _ => "",
    };

    /// <summary>저장해 둔 직접 지정을 되살린다. 쓸 수 있는지는 찾을 때 확인한다.</summary>
    public void RestoreManual(string? exePath, string? folder)
    {
        ManualExePath = exePath;
        ManualFolder = folder;
        NotifyAll();
    }

    /// <summary>실행 파일을 직접 지정한다. 쓸 수 없으면 이유를 보이고 지금 지정을 그대로 둔다.</summary>
    public bool TrySetManualExe(string path)
    {
        ExeErrorText = !CspLocator.HasExeName(path) ? Ui.Format("csp.notExe", CspLocator.ExeName)
            : !File.Exists(path) ? Ui.Get("csp.exeMissing")
            : "";
        if (ExeErrorText == "")
        {
            ManualExePath = path;
            ManualChanged?.Invoke(this, EventArgs.Empty);
        }

        NotifyAll();
        return ExeErrorText == "";
    }

    /// <summary>설정 폴더를 직접 지정한다. 쓸 수 없으면 이유를 보이고 지금 지정을 그대로 둔다.</summary>
    public bool TrySetManualFolder(string path)
    {
        FolderErrorText = !Directory.Exists(path) ? Ui.Get("csp.folderMissing")
            : !CspSettingsLocator.HasToolFile(path) ? Ui.Get("csp.notSettingsFolder")
            : "";
        if (FolderErrorText == "")
        {
            ManualFolder = path;
            ManualChanged?.Invoke(this, EventArgs.Empty);
        }

        NotifyAll();
        return FolderErrorText == "";
    }

    /// <summary>실행 파일과 설정 폴더의 직접 지정을 모두 취소한다. 이어서 다시 찾아야 화면에 반영된다.</summary>
    public void ClearManual()
    {
        ManualExePath = null;
        ManualFolder = null;
        NotifyAll();
        ManualChanged?.Invoke(this, EventArgs.Empty);
    }

    public void StartDetecting()
    {
        _isDetecting = true;
        NotifyAll();
    }

    public void Show(CspInstall? install, IReadOnlyList<CspSettingsFolder> folders)
    {
        _searched = true;
        _isDetecting = false;
        HasDetectFailed = false;
        Install = install;
        Folders = folders;
        _selectedFolder = folders.Count > 0 ? folders[0] : null;
        ExeErrorText = IsMissing(ManualExePath, install?.ExePath) ? Ui.Get("csp.manualExeGone") : "";
        FolderErrorText = IsMissing(ManualFolder, _selectedFolder?.FolderPath) ? Ui.Get("csp.manualFolderGone") : "";
        NotifyAll();
    }

    /// <summary>찾다가 오류가 났음을 알린다. 앞서 찾은 결과는 그대로 둔다.</summary>
    public void ShowFailure(string reason)
    {
        _searched = true;
        _isDetecting = false;
        HasDetectFailed = true;
        ExeErrorText = Ui.Format("csp.detectFailed", reason);
        NotifyAll();
    }

    private static bool IsMissing(string? manual, string? used) =>
        manual is not null && !manual.Equals(used, StringComparison.OrdinalIgnoreCase);

    // 이름이 비어 있으면 모든 속성이 바뀐 것으로 본다
    private void NotifyAll() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
}

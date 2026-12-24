namespace PaletteNudge.Csp;

/// <summary>CSP 설치 위치를 알려 주는 단서. 모두 읽기만 한다.</summary>
internal interface ICspInstallClues
{
    /// <summary>실행 중인 CSP의 실행 파일 경로.</summary>
    IEnumerable<string> RunningExePaths();

    /// <summary>.clip 파일을 여는 명령(CLIPStudioPaint.exe).</summary>
    string? ClipFileOpenCommand();

    /// <summary>clipstudio:// 주소를 여는 명령(CLIPStudio.exe).</summary>
    string? ClipStudioUrlOpenCommand();

    /// <summary>프로그램 제거 정보에 적힌 설치 폴더.</summary>
    IEnumerable<string> UninstallLocations();

    /// <summary>기본 설치 폴더.</summary>
    IEnumerable<string> DefaultFolders();
}

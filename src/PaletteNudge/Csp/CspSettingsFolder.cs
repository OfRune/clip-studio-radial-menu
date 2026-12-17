using System.IO;

namespace PaletteNudge.Csp;

/// <summary>CSP의 사용자 설정 폴더 하나와 그 안의 도구 파일 상태.</summary>
internal sealed record CspSettingsFolder(string FolderPath, ToolFileState ToolFile)
{
    public string ToolFilePath => ToolFilePathIn(FolderPath);

    public static string ToolFilePathIn(string folder) => Path.Combine(folder, "Tool", "EditImageTool.todb");
}

internal enum ToolFileState
{
    /// <summary>필요한 표와 열이 모두 있어 읽기 기능을 쓸 수 있다.</summary>
    Supported,

    /// <summary>필요한 표나 열이 없다.</summary>
    Unsupported,

    /// <summary>파일을 열지 못해 구조를 확인하지 못했다.</summary>
    Unreadable,
}

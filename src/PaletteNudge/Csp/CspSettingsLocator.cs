using System.IO;

namespace PaletteNudge.Csp;

/// <summary>CSP의 사용자 설정 폴더를 찾는다(FR-018). 파일을 읽기만 한다.</summary>
/// <param name="roots">찾아볼 폴더. 앞의 폴더에서 찾으면 뒤의 폴더는 보지 않는다.</param>
internal sealed class CspSettingsLocator(IReadOnlyList<string> roots)
{
    private static readonly string ToolFile = Path.Combine("Tool", "EditImageTool.todb");

    /// <summary>현재 위치(AppData)에서 먼저 찾고, 없을 때만 구버전 위치(문서)에서 찾는다(FR-018).</summary>
    public static CspSettingsLocator ForCurrentUser() => new(
    [
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "CELSYSUserData", "CELSYS"),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "CELSYS"),
    ]);

    /// <summary>도구 파일이 있는 설정 폴더를 최근에 수정된 순서로 돌려준다. 없으면 빈 목록.</summary>
    /// <param name="manualFolder">사용자가 직접 지정한 폴더. 쓸 수 있으면 목록 맨 앞에 둔다(FR-019). 다른 폴더로 바꿀 수 있게 찾은 폴더도 남긴다(FR-018).</param>
    public IReadOnlyList<CspSettingsFolder> FindFolders(string? manualFolder = null) =>
        new[] { manualFolder }
            .OfType<string>()
            .Where(HasToolFile)
            .Concat(FindAutomatically())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Select(folder => new CspSettingsFolder(folder, ToolFileInspector.Inspect(Path.Combine(folder, ToolFile))))
            .ToList();

    internal static bool HasToolFile(string folder) => File.Exists(Path.Combine(folder, ToolFile));

    private List<string> FindAutomatically() =>
        roots
            .Select(root => SafeRead.OrEmpty(() => FoldersWithToolFile(root)))
            .FirstOrDefault(folders => folders.Count > 0, []);

    // 폴더 이름(예: CLIPStudioPaintVer1_5_0)은 버전마다 다를 수 있어 도구 파일이 있는지로만 판단한다.
    // 설정 폴더는 CELSYS 바로 아래에 있다. 더 깊이 찾으면 사용자가 안에 둔 백업까지 후보가 되므로 한 단계만 본다.
    private static IEnumerable<string> FoldersWithToolFile(string root) =>
        Directory.Exists(root)
            ? Directory.EnumerateDirectories(root)
                .Where(HasToolFile)
                .OrderByDescending(folder => File.GetLastWriteTimeUtc(Path.Combine(folder, ToolFile)))
            : [];
}

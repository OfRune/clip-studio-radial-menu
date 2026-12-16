using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Security;

namespace PaletteNudge.Csp;

/// <summary>CSP 실행 파일의 위치와 버전을 찾는다(FR-017). 파일과 레지스트리를 읽기만 한다.</summary>
internal sealed class CspLocator(ICspInstallClues clues)
{
    internal const string ExeName = "CLIPStudioPaint.exe";

    /// <summary>설치 폴더(CELSYS)에서 실행 파일까지는 두 단계다. 여유를 두되 드라이브 전체를 뒤지지 않게 막는다.</summary>
    private const int MaxSearchDepth = 4;

    /// <summary>찾은 설치를 믿을 만한 단서 순서로 돌려준다. 없으면 빈 목록.</summary>
    public IReadOnlyList<CspInstall> FindInstalls()
    {
        Func<IEnumerable<string>>[] sources =
        [
            clues.RunningExePaths,
            () => ExeFromClipFileCommand(clues.ClipFileOpenCommand()),
            () => ExeFromClipStudioCommand(clues.ClipStudioUrlOpenCommand()),
            () => clues.UninstallLocations().SelectMany(SearchExe),
            () => clues.DefaultFolders().SelectMany(SearchExe),
        ];

        return sources
            .SelectMany(ReadOrEmpty)
            .Where(path => Path.GetFileName(path).Equals(ExeName, StringComparison.OrdinalIgnoreCase) && File.Exists(path))
            .Select(Path.GetFullPath)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Select(path => new CspInstall(path, ReadFileVersion(path)))
            .ToList();
    }

    /// <summary>
    /// 레지스트리의 실행 명령에서 실행 파일 경로만 꺼낸다.
    /// CSP는 공백이 든 경로를 따옴표 없이 적으므로(예: C:\Program Files\...\A.exe "%1") .exe까지를 경로로 본다.
    /// </summary>
    internal static string? ParseExePath(string? command)
    {
        var text = command?.Trim() ?? "";
        if (text.StartsWith('"'))
        {
            var close = text.IndexOf('"', 1);
            return close > 1 ? text[1..close] : null;
        }

        for (var from = 0; text.IndexOf(".exe", from, StringComparison.OrdinalIgnoreCase) is var at and >= 0; from = at + 1)
        {
            var end = at + ".exe".Length;
            if (end == text.Length || char.IsWhiteSpace(text[end]))
            {
                return text[..end];
            }
        }

        return null;
    }

    private static IEnumerable<string> ExeFromClipFileCommand(string? command) =>
        ParseExePath(command) is { } path ? [path] : [];

    // CLIPStudio.exe는 "CLIP STUDIO" 폴더에, Paint는 그 옆 "CLIP STUDIO PAINT" 폴더에 있다
    private static IEnumerable<string> ExeFromClipStudioCommand(string? command) =>
        Path.GetDirectoryName(Path.GetDirectoryName(ParseExePath(command))) is { } parent
            ? [Path.Combine(parent, "CLIP STUDIO PAINT", ExeName)]
            : [];

    private static IEnumerable<string> SearchExe(string folder) =>
        Directory.Exists(folder)
            ? Directory.EnumerateFiles(folder, ExeName, new EnumerationOptions
            {
                RecurseSubdirectories = true,
                MaxRecursionDepth = MaxSearchDepth,
                IgnoreInaccessible = true,
                MatchCasing = MatchCasing.CaseInsensitive,
            })
            : [];

    // 단서 하나를 읽지 못해도 나머지 단서로 계속 찾는다
    private static List<string> ReadOrEmpty(Func<IEnumerable<string>> source)
    {
        try
        {
            return source().ToList();
        }
        catch (Exception e) when (IsReadFailure(e))
        {
            return [];
        }
    }

    private static Version? ReadFileVersion(string path)
    {
        try
        {
            var info = FileVersionInfo.GetVersionInfo(path);
            return info.FileVersion is null
                ? null
                : new Version(info.FileMajorPart, info.FileMinorPart, info.FileBuildPart);
        }
        catch (Exception e) when (IsReadFailure(e))
        {
            return null;
        }
    }

    private static bool IsReadFailure(Exception e) =>
        e is IOException or UnauthorizedAccessException or SecurityException or Win32Exception;
}

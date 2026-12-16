using System.Diagnostics;
using System.IO;
using Microsoft.Win32;

namespace PaletteNudge.Csp;

/// <summary>실행 중인 프로세스와 레지스트리에서 단서를 읽는다.</summary>
internal sealed class WindowsCspInstallClues : ICspInstallClues
{
    private const string UninstallKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall";

    public IEnumerable<string> RunningExePaths()
    {
        foreach (var process in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(CspLocator.ExeName)))
        {
            using (process)
            {
                if (NativeMethods.GetProcessImagePath((uint)process.Id) is { } path)
                {
                    yield return path;
                }
            }
        }
    }

    public string? ClipFileOpenCommand() => ReadOpenCommand("clipFile");

    public string? ClipStudioUrlOpenCommand() => ReadOpenCommand("clipstudio");

    public IEnumerable<string> UninstallLocations()
    {
        // CSP 설치 프로그램은 32비트 영역(WOW6432Node)에 제거 정보를 쓴다
        using var root = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry32);
        using var uninstall = root.OpenSubKey(UninstallKey);
        foreach (var name in uninstall?.GetSubKeyNames() ?? [])
        {
            using var entry = uninstall!.OpenSubKey(name);
            if (entry?.GetValue("DisplayName") is string displayName
                && displayName.StartsWith("CLIP STUDIO PAINT", StringComparison.OrdinalIgnoreCase)
                && entry.GetValue("InstallLocation") is string location)
            {
                yield return location;
            }
        }
    }

    public IEnumerable<string> DefaultFolders() =>
    [
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "CELSYS"),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "CELSYS"),
    ];

    private static string? ReadOpenCommand(string className)
    {
        using var key = Registry.LocalMachine.OpenSubKey($@"SOFTWARE\Classes\{className}\shell\open\command");
        return key?.GetValue(null) as string;
    }
}

using System.Diagnostics;
using System.IO;

namespace PaletteNudge.Csp;

internal static class CspProcess
{
    /// <summary>CSP가 하나라도 실행 중인지. 실행 파일의 경로를 읽을 수 없는 프로세스도 실행 중으로 본다.</summary>
    public static bool IsRunning() => FindIds().Count > 0;

    /// <summary>CSP의 권한이 앱보다 높아 Windows가 앱이 보낸 키를 막는지(FR-008). 조회할 수 없으면 false.</summary>
    public static bool BlocksKeys() =>
        BlocksKeys(FindIds().Select(NativeMethods.GetIntegrityLevel), NativeMethods.GetIntegrityLevel(Environment.ProcessId));

    internal static bool BlocksKeys(IEnumerable<uint?> cspLevels, uint? appLevel) =>
        // null과 비교하면 항상 false라서, 조회하지 못한 쪽이 있으면 막힌다고 보지 않는다
        cspLevels.Any(level => level > appLevel);

    private static List<int> FindIds()
    {
        var ids = new List<int>();
        foreach (var process in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(CspLocator.ExeName)))
        {
            ids.Add(process.Id);
            process.Dispose();
        }

        return ids;
    }
}

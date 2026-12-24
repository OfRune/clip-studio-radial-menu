using System.ComponentModel;
using System.Diagnostics;
using System.IO;

namespace PaletteNudge.Csp;

internal static class CspProcess
{
    /// <summary>CSP가 하나라도 실행 중인지. 실행 파일의 경로를 읽을 수 없는 프로세스도 실행 중으로 본다.</summary>
    public static bool IsRunning() => FindIds().Count > 0;

    /// <summary>CSP의 권한이 앱보다 높아 Windows가 앱이 보낸 키를 막는지(FR-008). 조회할 수 없으면 false.</summary>
    public static bool BlocksKeys()
    {
        try
        {
            return BlocksKeys(FindIds().Select(NativeMethods.GetIntegrityLevel), NativeMethods.GetIntegrityLevel(Environment.ProcessId));
        }
        catch (Exception e) when (e is Win32Exception or InvalidOperationException)
        {
            // 프로세스 목록을 읽지 못했다. 다음 확인에서 다시 읽는다
            return false;
        }
    }

    /// <summary>CSP의 주 창을 앞으로 가져오려고 시도한다(FR-016). 앱이 활성 창일 때만 Windows가 허락한다. 결과는 활성 창으로 확인한다.</summary>
    public static void BringForward()
    {
        var processes = Process.GetProcessesByName(Path.GetFileNameWithoutExtension(CspLocator.ExeName));
        try
        {
            if (processes.Select(process => process.MainWindowHandle).FirstOrDefault(window => window != 0) is var window and not 0)
            {
                NativeMethods.BringForward(window);
            }
        }
        finally
        {
            foreach (var process in processes)
            {
                process.Dispose();
            }
        }
    }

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

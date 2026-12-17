using System.Diagnostics;
using System.IO;

namespace PaletteNudge.Csp;

internal static class CspProcess
{
    /// <summary>CSP가 하나라도 실행 중인지. 실행 파일의 경로를 읽을 수 없는 프로세스도 실행 중으로 본다.</summary>
    public static bool IsRunning()
    {
        var processes = Process.GetProcessesByName(Path.GetFileNameWithoutExtension(CspLocator.ExeName));
        foreach (var process in processes)
        {
            process.Dispose();
        }

        return processes.Length > 0;
    }
}

using PaletteNudge.Csp;

namespace PaletteNudge.Relay;

internal static class ActiveWindow
{
    /// <summary>활성 창이 CSP의 창인지. 창 제목이 아니라 실행 파일 이름으로 판단한다(FR-005).</summary>
    public static bool IsCsp()
    {
        var window = NativeMethods.GetForegroundWindow();
        return window != 0
            && NativeMethods.GetWindowThreadProcessId(window, out var processId) != 0
            && NativeMethods.GetProcessImagePath(processId) is { } path
            && CspLocator.HasExeName(path);
    }
}

using System.Runtime.InteropServices;

namespace PaletteNudge;

/// <summary>Windows API 호출을 모아 두는 곳. 다른 클래스에서 P/Invoke를 직접 선언하지 않는다.</summary>
internal static class NativeMethods
{
    /// <summary>활성 창의 핸들. 활성 창이 없으면 0.</summary>
    [DllImport("user32.dll")]
    internal static extern nint GetForegroundWindow();

    /// <summary>창을 만든 스레드 ID를 돌려주고 프로세스 ID를 채운다. 창이 없으면 0.</summary>
    [DllImport("user32.dll", SetLastError = true)]
    internal static extern uint GetWindowThreadProcessId(nint hWnd, out uint processId);
}

using System.Runtime.InteropServices;

namespace PaletteNudge;

/// <summary>Windows API 호출을 모아 두는 곳. 다른 클래스에서 P/Invoke를 직접 선언하지 않는다.</summary>
internal static class NativeMethods
{
    /// <summary>관리자 권한으로 실행된 프로세스에도 허용되는 가장 낮은 조회 권한.</summary>
    private const uint ProcessQueryLimitedInformation = 0x1000;

    /// <summary>활성 창의 핸들. 활성 창이 없으면 0.</summary>
    [DllImport("user32.dll")]
    internal static extern nint GetForegroundWindow();

    /// <summary>창을 만든 스레드 ID를 돌려주고 프로세스 ID를 채운다. 창이 없으면 0.</summary>
    [DllImport("user32.dll", SetLastError = true)]
    internal static extern uint GetWindowThreadProcessId(nint hWnd, out uint processId);

    /// <summary>프로세스의 실행 파일 전체 경로. 이미 끝났거나 조회할 수 없으면 null.</summary>
    internal static string? GetProcessImagePath(uint processId)
    {
        var process = OpenProcess(ProcessQueryLimitedInformation, false, processId);
        if (process == 0)
        {
            return null;
        }

        try
        {
            var buffer = new char[32768];
            var length = (uint)buffer.Length;
            return QueryFullProcessImageName(process, 0, buffer, ref length)
                ? new string(buffer, 0, (int)length)
                : null;
        }
        finally
        {
            CloseHandle(process);
        }
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern nint OpenProcess(uint access, [MarshalAs(UnmanagedType.Bool)] bool inheritHandle, uint processId);

    [DllImport("kernel32.dll", EntryPoint = "QueryFullProcessImageNameW", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool QueryFullProcessImageName(nint process, uint flags, [Out] char[] path, ref uint length);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseHandle(nint handle);
}

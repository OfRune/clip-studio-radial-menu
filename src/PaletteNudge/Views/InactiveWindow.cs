using System.Windows;
using System.Windows.Interop;

namespace PaletteNudge.Views;

/// <summary>
/// 누르거나 보여도 활성 창이 되지 않는 창으로 만든다. 활성 창이 바뀌면 CSP가 활성 창이 아니게 되어 바로 실행 키 등록이 풀린다(FR-005).
/// </summary>
internal static class InactiveWindow
{
    /// <summary>창 핸들이 만들어지기 전에 부른다.</summary>
    public static void Attach(Window window) => window.SourceInitialized += (_, _) =>
    {
        // 창을 보이기 전에 핸들만 만들 때도 부르므로 화면 요소가 아니라 핸들로 찾는다
        var handle = new WindowInteropHelper(window).Handle;
        NativeMethods.MakeNoActivate(handle);
        HwndSource.FromHwnd(handle)!.AddHook(KeepInactive);
    };

    private static nint KeepInactive(nint window, int message, nint wParam, nint lParam, ref bool handled)
    {
        if (message == NativeMethods.MouseActivateMessage)
        {
            handled = true;
            return NativeMethods.NoActivate;
        }

        return 0;
    }
}

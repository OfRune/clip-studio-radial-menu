using System.Windows.Interop;

namespace PaletteNudge.Tests;

public class MainWindowTests
{
    [Fact]
    public void 메인_창을_만들면_이_프로세스의_창_핸들이_생긴다()
    {
        RunOnStaThread(() =>
        {
            var window = new MainWindow();
            try
            {
                var handle = new WindowInteropHelper(window).EnsureHandle();

                var threadId = NativeMethods.GetWindowThreadProcessId(handle, out var processId);

                Assert.Equal("paletteNudge", window.Title);
                Assert.NotEqual(0u, threadId);
                Assert.Equal((uint)Environment.ProcessId, processId);
            }
            finally
            {
                window.Close();
            }
        });
    }

    // WPF 창은 STA 스레드에서만 만들 수 있다
    private static void RunOnStaThread(Action action)
    {
        Exception? error = null;
        var thread = new Thread(() => error = Record.Exception(action));
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (error is not null)
        {
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Throw(error);
        }
    }
}

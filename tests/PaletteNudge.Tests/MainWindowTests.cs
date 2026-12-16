using System.Windows.Interop;
using System.Windows.Threading;
using PaletteNudge.Csp;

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

    [Fact]
    public void 다시_찾아_목록이_바뀌어도_사용자가_고르지_않은_폴더는_직접_지정이_되지_않는다()
    {
        RunOnStaThread(() =>
        {
            var window = new MainWindow();
            var status = (CspStatusViewModel)window.DataContext;
            CspSettingsFolder Folder(string name) => new(name, ToolFileState.Supported);

            status.Show(null, [Folder("A"), Folder("B")]);
            UpdateBindings();
            status.Show(null, [Folder("C"), Folder("D")]);
            UpdateBindings();

            Assert.Equal(Folder("C"), window.FolderList.SelectedItem);
            Assert.Null(status.ManualFolder);

            window.FolderList.SelectedItem = Folder("D");
            Assert.Equal("D", status.ManualFolder);
            window.Close();
        });
    }

    private static void UpdateBindings() => Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);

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

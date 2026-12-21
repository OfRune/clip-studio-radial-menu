using System.Windows.Interop;
using System.Windows.Threading;
using System.IO;
using PaletteNudge.Csp;
using PaletteNudge.Logging;
using PaletteNudge.Settings;
using PaletteNudge.Slots;
using PaletteNudge.Tests.Tools;

namespace PaletteNudge.Tests;

public sealed class MainWindowTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("paletteNudge-test-").FullName;

    private readonly LogService _log;

    public MainWindowTests() => _log = new LogService(Path.Combine(_root, "logs"));

    public void Dispose()
    {
        _log.Dispose();
        Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public void 메인_창을_만들면_이_프로세스의_창_핸들이_생긴다()
    {
        RunOnStaThread(() =>
        {
            var window = CreateWindow();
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
            var window = CreateWindow();
            var status = (CspStatusViewModel)window.DataContext;
            CspSettingsFolder Folder(string name) => new(name, ToolFileState.Supported);

            status.Show(null, [Folder("A"), Folder("B")]);
            UpdateBindings();
            status.Show(null, [Folder("C"), Folder("D")]);
            UpdateBindings();

            Assert.Equal(Folder("C"), window.CspArea.FolderList.SelectedItem);
            Assert.Null(status.ManualFolder);

            window.CspArea.FolderList.SelectedItem = Folder("D");
            Assert.Equal("D", status.ManualFolder);
            window.Close();
        });
    }

    [Fact]
    public void 직접_지정을_저장하고_다음_실행에_되살리며_자동으로_찾기를_누르면_지운다()
    {
        Directory.CreateDirectory(Path.Combine(_root, "Tool"));
        File.WriteAllText(Path.Combine(_root, "Tool", "EditImageTool.todb"), "");
        RunOnStaThread(() =>
        {
            var first = StatusOf(CreateWindow());
            Assert.True(first.TrySetManualFolder(_root));

            var second = StatusOf(CreateWindow());
            Assert.Equal(_root, second.ManualFolder);
            Assert.Null(second.ManualExePath);
            second.ClearManual();

            Assert.Null(StatusOf(CreateWindow()).ManualFolder);
        });
    }

    [Fact]
    public void 설정_파일이_깨져_있으면_창에_알린다()
    {
        File.WriteAllText(Path.Combine(_root, "settings.json"), "{");
        RunOnStaThread(() =>
        {
            var window = CreateWindow();

            Assert.Contains("기본 상태로 시작했습니다", window.SettingsNotice.Text);
            Assert.Equal(0x70, SlotsOf(window)[0].VirtualKey);
        });

        Assert.True(_log.Close(TimeSpan.FromSeconds(30)));
        Assert.Contains("SettingsStore.Load", File.ReadAllText(Assert.Single(Directory.GetFiles(_log.Folder))));
    }

    [Fact]
    public void 기준_키_지정은_확인한_버전의_도구를_읽었을_때만_시작할_수_있다()
    {
        var settings = Path.Combine(_root, "csp");
        Directory.CreateDirectory(Path.Combine(settings, "Tool"));
        FakeToolFile.CreatePens(CspSettingsFolder.ToolFilePathIn(settings));
        CspInstall Install(int major) => new("CLIPStudioPaint.exe", new Version(major, 0));
        IReadOnlyList<CspSettingsFolder> folders = [new(settings, ToolFileState.Supported)];
        RunOnStaThread(() =>
        {
            var window = CreateWindow();
            Assert.False(window.CspArea.SetupButton.IsEnabled);

            StatusOf(window).Show(Install(1), folders);
            Assert.True(SpinWait.SpinUntil(
                () =>
                {
                    UpdateBindings();
                    return window.CspArea.SetupButton.IsEnabled;
                },
                TimeSpan.FromSeconds(10)));

            StatusOf(window).Show(Install(2), folders);
            Assert.False(window.CspArea.SetupButton.IsEnabled);
            Assert.Contains("1.x", (string)window.CspArea.SetupButton.ToolTip);

            StatusOf(window).Show(null, folders);
            Assert.Contains("찾지 못했습니다", (string)window.CspArea.SetupButton.ToolTip);
        });
    }

    [Fact]
    public void 키_사이_간격을_저장하고_다음_실행에_되살린다()
    {
        RunOnStaThread(() =>
        {
            var window = CreateWindow();
            UpdateBindings();
            Assert.Equal(0, window.CspArea.GapList.SelectedItem);
            window.CspArea.GapList.SelectedItem = 20;

            var next = CreateWindow();
            UpdateBindings();
            Assert.Equal(20, next.CspArea.GapList.SelectedItem);
        });
    }

    [Fact]
    public void CSP의_권한이_더_높을_때만_원인과_해결_방법을_보인다()
    {
        RunOnStaThread(() =>
        {
            var window = CreateWindow();
            Assert.Equal("", window.PermissionNotice.Text);

            window.ShowPermissionNotice(blocksKeys: true);
            Assert.Contains("관리자 권한", window.PermissionNotice.Text);

            window.ShowPermissionNotice(blocksKeys: false);
            Assert.Equal("", window.PermissionNotice.Text);
        });
    }

    [Fact]
    public void 처음에_기본_슬롯_키를_넣고_바꾼_키를_다음_실행에_되살린다()
    {
        RunOnStaThread(() =>
        {
            var slots = SlotsOf(CreateWindow());
            Assert.Equal([0x70, 0x71, 0x72, 0x73, 0x74, 0x75, 0x76, 0x77], slots.Select(row => row.VirtualKey));
            slots[2].StartCapture();
            slots[2].Press('Q', hasModifier: false);
            slots[3].Clear();

            Assert.Equal([0x70, 0x71, 'Q', null, 0x74, 0x75, 0x76, 0x77], SlotsOf(CreateWindow()).Select(row => row.VirtualKey));
        });
    }

    [Fact]
    public void 다시_실행한_앱의_요청으로_최소화한_창을_되돌린다()
    {
        RunOnStaThread(() =>
        {
            var window = CreateWindow();
            try
            {
                window.ShowActivated = false;
                window.Show();
                window.WindowState = System.Windows.WindowState.Minimized;

                window.BringToFront();

                Assert.Equal(System.Windows.WindowState.Normal, window.WindowState);
                Assert.True(window.IsVisible);
            }
            finally
            {
                window.Close();
            }
        });
    }

    private static IReadOnlyList<SlotRow> SlotsOf(MainWindow window) => ((SlotListViewModel)window.SlotArea.DataContext).Slots;

    private MainWindow CreateWindow() => new(new SettingsStore(_root), _log, _log.Folder);

    private static CspStatusViewModel StatusOf(MainWindow window) => (CspStatusViewModel)window.DataContext;

    private static void UpdateBindings() => Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);

    // WPF 창은 STA 스레드에서만 만들 수 있다
    private static void RunOnStaThread(Action action)
    {
        Exception? error = null;
        var thread = new Thread(() =>
        {
            // 실제 앱처럼 await 뒤에도 창을 만든 스레드에서 이어지게 한다
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
            error = Record.Exception(action);
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (error is not null)
        {
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Throw(error);
        }
    }
}

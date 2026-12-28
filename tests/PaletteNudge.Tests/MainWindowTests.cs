using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using PaletteNudge.Csp;
using PaletteNudge.Assign;
using PaletteNudge.Logging;
using PaletteNudge.Notify;
using PaletteNudge.Presets;
using PaletteNudge.Settings;
using PaletteNudge.Slots;
using PaletteNudge.Tests.Tools;
using PaletteNudge.Views;

namespace PaletteNudge.Tests;

[Collection(WpfCollection.Name)]
public sealed class MainWindowTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("paletteNudge-test-").FullName;

    private readonly LogService _log;

    public MainWindowTests() => _log = new LogService(Path.Combine(_root, "logs"));

    public void Dispose()
    {
        Assert.True(_log.Close(TimeSpan.FromSeconds(30)));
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
            Assert.All(DirectKeysOf(window), row => Assert.Null(row.Key.VirtualKey));
        });

        Assert.True(_log.Close(TimeSpan.FromSeconds(30)));
        Assert.Contains("SettingsStore.Load", File.ReadAllText(Assert.Single(Directory.GetFiles(_log.Folder))));
    }

    [Fact]
    public void 기준_키가_없는_CSP에서_복원을_누르면_확인_화면_없이_알린다()
    {
        var settings = Path.Combine(_root, "csp");
        Directory.CreateDirectory(Path.Combine(settings, "Tool"));
        FakeToolFile.CreatePens(CspSettingsFolder.ToolFilePathIn(settings));
        FakeToolFile.Execute(CspSettingsFolder.ToolFilePathIn(settings), "UPDATE Node SET NodeShortCutKey = 0");
        RunOnStaThread(() =>
        {
            var window = CreateWindow();
            StatusOf(window).Show(new CspInstall("CLIPStudioPaint.exe", new Version(1, 0)), [new(settings, ToolFileState.Supported)]);
            Assert.True(SpinWait.SpinUntil(
                () =>
                {
                    UpdateBindings();
                    return window.InfoArea.RestoreKeysButton.IsEnabled;
                },
                TimeSpan.FromSeconds(30)));

            window.InfoArea.RestoreKeysButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));

            Assert.Contains("되돌릴 것이 없습니다", window.InfoArea.RestoreStatusText.Text);
            Assert.Empty(window.OwnedWindows);
        });
    }

    [Fact]
    public void 기준_키_지정은_지원하는_버전의_도구를_읽었을_때만_시작할_수_있다()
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
                TimeSpan.FromSeconds(30)));

            StatusOf(window).Show(Install(6), folders);
            Assert.False(window.CspArea.SetupButton.IsEnabled);
            Assert.Contains("1.x~5.x", (string)window.CspArea.SetupButton.ToolTip);

            StatusOf(window).Show(null, folders);
            Assert.Contains("찾지 못했습니다", (string)window.CspArea.SetupButton.ToolTip);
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
    public void 바로_실행_키는_처음에_비어_있고_키와_연결이_모두_있는_줄만_다음_실행에_되살린다()
    {
        RunOnStaThread(() =>
        {
            var window = CreateWindow();
            var rows = DirectKeysOf(window);
            Assert.All(rows, row => Assert.Equal((null, null), (row.Key.VirtualKey, row.Link)));
            foreach (var (index, key) in new[] { (0, 'Q'), (2, 'W') })
            {
                rows[index].Key.StartCapture();
                rows[index].Key.Press(key, hasModifier: false);
            }

            var assign = (SlotAssignViewModel)window.SlotArea.DataContext;
            assign.SelectedSlot = rows[2];
            assign.Assign(assign.Items.Rows.First(row => row.Feature?.Item.Id == "F0272"));

            var saved = Assert.Single(new SettingsStore(_root).Current.Slots);
            Assert.Equal((3, 'W', "F0272"), (saved.No, (char)saved.Key!.Vk, saved.Link?.FeatureId));
            var next = DirectKeysOf(CreateWindow());
            Assert.Equal([null, null, 'W', null, null, null, null, null], next.Select(row => row.Key.VirtualKey));
            Assert.Equal("F0272", next[2].Link?.FeatureId);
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

    [Fact]
    public void 트레이에_상주하면_창을_닫아도_숨기기만_하고_종료해야_닫힌다()
    {
        RunOnStaThread(() =>
        {
            var window = new MainWindow(new SettingsStore(_root), _log, _log) { HidesOnClose = true, ShowActivated = false };
            var closed = false;
            window.Closed += (_, _) => closed = true;
            window.Show();

            window.Close();
            Assert.False(window.IsVisible);
            Assert.False(closed);

            // 숨어 있던 창을 열면 첫 세트를 편집한다. 보이는 창은 편집하던 세트를 지킨다
            window.Presets.Apply("편집");
            window.BringToFront();
            Assert.Equal((true, "그리기"), (window.IsVisible, window.Presets.CurrentName));
            window.Presets.Apply("편집");
            window.BringToFront();
            Assert.Equal("편집", window.Presets.CurrentName);

            window.Exit();
            Assert.True(closed);
        });
    }

    [Fact]
    public void 처음_실행에_기본_세트_2개를_저장하고_지운_뒤_다시_실행해도_되살리지_않는다()
    {
        var notices = new NoticeService((_, _, _, _, _) => MessageBoxResult.Yes, () => DateTime.UtcNow);
        RunOnStaThread(() =>
        {
            var window = new MainWindow(new SettingsStore(_root), _log, _log, notices);
            Assert.Equal(["그리기", "편집"], window.Presets.Names);
            Assert.Equal([0x70, 0x71], window.Presets.Presets.Select(row => row.VirtualKey));
            var saved = new SettingsStore(_root).Current;
            Assert.Equal((2, 0), (saved.Presets.Count, saved.Slots.Count));
            Assert.All(((SlotAssignViewModel)window.SlotArea.DataContext).Slots.Slots, slot => Assert.NotNull(slot.Link?.SubToolUuid));

            window.Presets.Apply("편집");
            window.Presets.Delete();
            window.Exit();
        });

        RunOnStaThread(() =>
        {
            var window = new MainWindow(new SettingsStore(_root), _log, _log);
            Assert.Equal(["그리기"], window.Presets.Names);
            window.Exit();
        });
    }

    [Fact]
    public void 연결을_바꾸면_편집할_세트에_저장하고_다시_실행하면_첫_세트를_편집한다()
    {
        RunOnStaThread(() =>
        {
            var window = new MainWindow(new SettingsStore(_root), _log, _log);
            window.Presets.Apply("편집");
            var slots = ((SlotAssignViewModel)window.SlotArea.DataContext).Slots;
            slots.Slots[0].Label = "내 이름";
            slots.Unlink(slots.Slots[1]);
            window.Exit();
        });

        var saved = new SettingsStore(_root).Current;
        var preset = Assert.Single(saved.Presets, preset => preset.Name == "편집");
        Assert.Equal(("편집", "내 이름", null), (preset.Name, preset.Slots[0].Link?.Label, preset.Slots[1].Link));
        Assert.Empty(saved.Slots);
        RunOnStaThread(() =>
        {
            var window = new MainWindow(new SettingsStore(_root), _log, _log);
            Assert.Equal((2, "그리기"), (window.Presets.Names.Count, window.Presets.CurrentName));
            window.Exit();
        });
    }

    [Fact]
    public void 슬롯_영역에서_세트_키를_지정하면_저장하고_다시_실행해도_남는다()
    {
        const int F6 = 0x75;
        RunOnStaThread(() =>
        {
            var window = new MainWindow(new SettingsStore(_root), _log, _log);
            var button = window.SlotArea.SetBar.SetKeyBox.KeyButton;
            Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);

            button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            var input = Assert.IsType<PresetRow>(button.DataContext);
            Assert.True(input.IsCapturing);
            input.HandleKey(Key.F6, hasModifier: false, isRepeat: false);
            Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);

            Assert.Equal("F6", button.Content);
            Assert.Equal(new SlotKeySettings { Vk = F6, Name = "F6" }, new SettingsStore(_root).Current.Presets[0].Key);
            window.Exit();
        });

        RunOnStaThread(() =>
        {
            var window = new MainWindow(new SettingsStore(_root), _log, _log);
            Assert.Equal(F6, window.Presets.Presets[0].VirtualKey);
            window.Exit();
        });
    }

    [Fact]
    public void 종료하면_창에_등록한_바로_실행_키를_Windows에서_모두_푼다()
    {
        const int F24 = 0x87;
        // 기본 세트 키(F1, F2)를 실제로 등록하지 않도록 세트 키가 없는 설정으로 시작한다
        new SettingsStore(_root).Save(new AppSettings());
        RunOnStaThread(() =>
        {
            var window = new MainWindow(new SettingsStore(_root), _log, _log) { HidesOnClose = true };
            window.StartWatching();
            window.Hotkeys.SetKey(8, F24);
            window.Hotkeys.SetActive(true);
            Assert.Equal([8], window.Hotkeys.Registered);
            // 창이 등록하고 있는 동안에는 다른 곳에서 같은 키를 등록할 수 없다
            Assert.NotNull(NativeMethods.RegisterKey(0, 91, F24));

            window.Close();
            Assert.Equal([8], window.Hotkeys.Registered);

            window.Exit();

            Assert.Empty(window.Hotkeys.Registered);
            Assert.Null(NativeMethods.RegisterKey(0, 91, F24));
            Assert.True(NativeMethods.UnregisterKey(0, 91));
        });
    }

    [Fact]
    public void 창을_띄우지_않고_시작해도_바로_실행_키를_받을_창_핸들을_만든다()
    {
        RunOnStaThread(() =>
        {
            var window = CreateWindow();

            window.StartWatching();
            window.StartWatching();

            Assert.NotEqual(0, new WindowInteropHelper(window).Handle);
            Assert.False(window.IsVisible);
            window.Exit();
        });
    }

    [Fact]
    public void 시작하면_설정이_정상이어도_설정_창을_열고_닫아도_트레이에_남는다()
    {
        new SettingsStore(_root).Save(new AppSettings { FirstRunSetupDone = true });
        RunOnStaThread(() =>
        {
            var shutdowns = 0;
            var (window, tray) = App.OpenShell(new SettingsStore(_root), _log, _log, () => shutdowns++);
            using (tray)
            {
                Assert.True(window.IsVisible);
                Assert.Equal("", window.SettingsNotice.Text);

                window.Close();
                Assert.False(window.IsVisible);
                Assert.Equal(0, shutdowns);
            }

            window.Exit();
        });
    }

    [Fact]
    public void 권한_차이로_키를_보낼_수_없으면_트레이를_주의로_바꾼다()
    {
        RunOnStaThread(() =>
        {
            var window = CreateWindow();

            window.ShowPermissionNotice(blocksKeys: true);
            Assert.Equal(PaletteNudge.Shell.TrayState.Caution, window.TrayStatus.State);

            window.ShowPermissionNotice(blocksKeys: false);
            Assert.Equal(PaletteNudge.Shell.TrayState.Waiting, window.TrayStatus.State);
        });
    }

    [Fact]
    public void CSP를_찾지_못했거나_찾다가_오류가_나면_트레이를_주의로_바꾼다()
    {
        IReadOnlyList<CspSettingsFolder> folders = [];
        RunOnStaThread(() =>
        {
            var window = CreateWindow();
            var status = StatusOf(window);

            status.Show(new CspInstall("CLIPStudioPaint.exe", new Version(1, 0)), folders);
            Assert.Equal(PaletteNudge.Shell.TrayState.Waiting, window.TrayStatus.State);

            status.ShowFailure("테스트");
            Assert.Equal(PaletteNudge.Shell.TrayState.Caution, window.TrayStatus.State);

            status.StartDetecting();
            Assert.Equal(PaletteNudge.Shell.TrayState.Waiting, window.TrayStatus.State);

            status.Show(null, folders);
            Assert.Equal(PaletteNudge.Shell.TrayState.Caution, window.TrayStatus.State);
        });
    }

    [Fact]
    public void 로그를_빼면_정보_영역의_로그_버튼을_숨긴다()
    {
        RunOnStaThread(() =>
        {
            Assert.True(CreateWindow().InfoArea.ShowsLogButtons);
            Assert.False(new MainWindow(new SettingsStore(_root), NullLog.Instance, null).InfoArea.ShowsLogButtons);
        });
    }

    [Fact]
    public void 로그_지우기는_확인을_받은_뒤에만_지우고_결과를_보인다()
    {
        _log.Write("csp", 1);
        Assert.True(_log.Close(TimeSpan.FromSeconds(30)));
        var answer = MessageBoxResult.No;
        var notices = new NoticeService((_, _, _, _, _) => answer, () => DateTime.UtcNow);
        RunOnStaThread(() =>
        {
            var window = new MainWindow(new SettingsStore(_root), _log, _log, notices);

            window.InfoArea.ClearLogsButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            Assert.NotEmpty(Directory.GetFiles(_log.Folder));
            Assert.Equal("", window.InfoArea.LogStatusText.Text);

            answer = MessageBoxResult.Yes;
            window.InfoArea.ClearLogsButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            Assert.Empty(Directory.GetFiles(_log.Folder));
            Assert.Equal("로그를 모두 지웠습니다", window.InfoArea.LogStatusText.Text);
        });
    }

    [Fact]
    public void 앱_설정_초기화는_확인을_받은_뒤_설정만_처음_상태로_되돌리고_다시_시작한다()
    {
        _log.Write("csp", 1);
        Assert.True(_log.Close(TimeSpan.FromSeconds(30)));
        var answer = MessageBoxResult.No;
        var notices = new NoticeService((_, _, _, _, _) => answer, () => DateTime.UtcNow);
        var path = Path.Combine(_root, "settings.json");
        var backup = Path.Combine(_root, "backups", "Original-1", "EditImageTool.todb");
        Directory.CreateDirectory(Path.GetDirectoryName(backup)!);
        File.WriteAllText(backup, "");
        new SettingsStore(_root).Save(new AppSettings { FirstRunSetupDone = true, Csp = new CspSettings { ExePath = @"D:\A\CLIPStudioPaint.exe" } });
        RunOnStaThread(() =>
        {
            var window = new MainWindow(new SettingsStore(_root), _log, _log, notices);
            var restarts = 0;
            window.RestartRequested += (_, _) => restarts++;
            void Press() => window.InfoArea.ResetSettingsButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));

            Press();
            Assert.Equal((0, true), (restarts, File.Exists(path)));

            answer = MessageBoxResult.Yes;
            using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                Press();
            }

            Assert.Equal((0, true), (restarts, File.Exists(path)));
            Assert.Contains("초기화하지 않았습니다", window.InfoArea.ResetStatusText.Text);

            Press();
            window.ScreenArea.SizeSlider.Value = 130;
            window.Exit();
            Assert.Equal((1, false), (restarts, File.Exists(path)));
            Assert.Single(Directory.GetFiles(_root, "settings.json.reset-*"));
            Assert.True(File.Exists(backup));
            Assert.NotEmpty(Directory.GetFiles(_log.Folder));

            var fresh = CreateWindow();
            fresh.Exit();
        });

        var settings = new SettingsStore(_root).Current;
        Assert.False(settings.FirstRunSetupDone);
        Assert.Null(settings.Csp.ExePath);
        Assert.Empty(settings.Slots);
    }

    [Fact]
    public void 색_테마를_고르면_저장하고_다시_열_때_그_테마가_골라져_있다()
    {
        RunOnStaThread(() =>
        {
            var window = CreateWindow();
            UpdateBindings();
            Assert.True(window.ScreenArea.GrayButton.IsChecked);

            window.ScreenArea.DarkGrayButton.IsChecked = true;
            window.Exit();
            Assert.Equal("darkGray", new SettingsStore(_root).Current.Theme);

            window = CreateWindow();
            UpdateBindings();
            Assert.True(window.ScreenArea.DarkGrayButton.IsChecked);
            window.Exit();
        });
    }

    [Fact]
    public void 퀵슬롯_크기를_바꾸면_저장하고_다시_열_때_그대로이며_기본값으로_되돌린다()
    {
        RunOnStaThread(() =>
        {
            var window = CreateWindow();
            UpdateBindings();
            Assert.Equal((100, false), (window.ScreenArea.SizeSlider.Value, window.ScreenArea.ResetSizeButton.IsEnabled));

            window.ScreenArea.SizeSlider.Value = 130;
            window.Exit();
            Assert.Equal(130, new SettingsStore(_root).Current.QuickSlotScale);

            window = CreateWindow();
            UpdateBindings();
            Assert.Equal(130, window.ScreenArea.SizeSlider.Value);
            window.ScreenArea.ResetSizeButton.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            window.Exit();
            Assert.Equal(100, new SettingsStore(_root).Current.QuickSlotScale);
        });
    }

    [Fact]
    public void 슬롯_영역의_CSP_연결로_가기를_누르면_CSP_연결_영역을_연다()
    {
        RunOnStaThread(() =>
        {
            var window = CreateWindow();
            try
            {
                window.SlotArea.GoToCspButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));

                Assert.Same(window.CspPage, window.Pages.SelectedItem);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void 영역은_슬롯_화면_CSP_연결_정보_네_개이고_세트는_슬롯_영역에서_바꾼다()
    {
        RunOnStaThread(() =>
        {
            var window = CreateWindow();
            try
            {
                Assert.Equal(["슬롯", "화면", "CSP 연결", "정보"], window.Pages.Items.Cast<TabItem>().Select(page => page.Header));
                Assert.Same(window.Presets, ((SlotAssignViewModel)window.SlotArea.DataContext).Presets);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void 원의_빈_조각으로_열면_슬롯_영역에서_그_세트의_그_칸이_골라져_있다()
    {
        RunOnStaThread(() =>
        {
            var window = CreateWindow();
            try
            {
                window.Pages.SelectedItem = window.CspPage;

                window.ShowSlot(window.Presets.Presets[1], 6);

                Assert.Same(window.SlotPage, window.Pages.SelectedItem);
                Assert.Same(window.Presets.Presets[1], window.Presets.Current);
                Assert.Equal(6, ((SlotAssignViewModel)window.SlotArea.DataContext).SelectedSlot.Number);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void 내보낸_세트를_가져오면_고른_것만_더해_저장하고_취소하거나_파일이_틀리면_그대로다()
    {
        RunOnStaThread(() =>
        {
            var file = Path.Combine(_root, "sets.json");
            var window = CreateWindow();
            try
            {
                window.ExportPresets(file);
                var before = new SettingsStore(_root).Current;
                window.ImportPresets(file, _ => false);
                Assert.Equal(before.Presets.Count, window.Presets.Saved.Count);

                window.ImportPresets(file, choice =>
                {
                    var view = new PresetImportWindow(choice);
                    UpdateBindings();
                    Assert.True(view.ImportButton.IsEnabled);
                    foreach (var row in choice.Rows.Skip(1))
                    {
                        row.IsChecked = false;
                    }

                    view.Close();
                    return true;
                });

                var saved = new SettingsStore(_root).Current;
                Assert.Equal(before.Presets.Count + 1, saved.Presets.Count);
                Assert.Equal(before.Presets[0].Name + " 2", saved.Presets[^1].Name);
                Assert.Equal(before.Csp, saved.Csp);
                Assert.Equal(before.Slots, saved.Slots);

                File.WriteAllText(file, "글자");
                window.ImportPresets(file, _ => throw new InvalidOperationException());
                Assert.Equal(PaletteNudge.Strings.Ui.Get("presetFile.badFormat"), window.InfoArea.PresetStatusText.Text);
                Assert.Equal(saved.Presets.Count, window.Presets.Saved.Count);
            }
            finally
            {
                window.Close();
            }
        });
    }

    private static IReadOnlyList<DirectKeyRow> DirectKeysOf(MainWindow window) => ((SlotAssignViewModel)window.SlotArea.DataContext).Slots.DirectKeys;

    private MainWindow CreateWindow() => new(new SettingsStore(_root), _log, _log);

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

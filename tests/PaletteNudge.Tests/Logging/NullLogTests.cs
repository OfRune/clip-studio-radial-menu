using System.IO;
using PaletteNudge.Csp;
using PaletteNudge.Logging;
using PaletteNudge.Relay;
using PaletteNudge.Settings;
using PaletteNudge.Slots;
using PaletteNudge.Tests.Tools;
using PaletteNudge.Tools;

namespace PaletteNudge.Tests.Logging;

/// <summary>로그 기능을 빼도(NullLog) 바로 실행 키 처리, 키 보내기, 도구 읽기가 그대로 동작한다(FR-049).</summary>
public sealed class NullLogTests : IDisposable
{
    private const int F5 = 0x74;

    private readonly string _root = Directory.CreateTempSubdirectory("paletteNudge-test-").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void 바로_실행_키를_누르면_연결된_키를_보낸다()
    {
        var slots = new SlotListViewModel(
            [
                new SlotSettings
                {
                    No = 1,
                    Key = new SlotKeySettings { Vk = F5 },
                    Link = new SlotLinkSettings { SubtoolUuid = "G", SubtoolName = "G펜" },
                },
            ],
            NullLog.Instance);
        slots.UseTools(new KeySequenceBuilder(
            ToolReadResult.Empty with { Tools = [new Tool("T", "펜", [new SubToolGroup("S", "펜", [new SubTool("G", "G펜", 49)])])] },
            menuKeys: null));
        var hotkeys = new HotkeyService((_, _) => null, _ => { });
        var sent = new List<KeySequence>();
        var receiver = new SlotKeyReceiver(
            slots,
            hotkeys,
            () => false,
            (keys, _) =>
            {
                sent.Add(keys);
                return Task.FromResult(SendResult.Sent);
            },
            NullLog.Instance,
            () => TimeSpan.Zero,
            _ => false,
            _ => Task.CompletedTask);

        receiver.SetCspActive(true);
        hotkeys.OnMessage(1);

        Assert.Equal([0x7C], Assert.Single(sent).VirtualKeys);
    }

    [Fact]
    public async Task 키_순서를_보낸다()
    {
        var sent = new List<KeySequence>();
        var relay = new RelayService(
            () => true,
            keys =>
            {
                sent.Add(keys);
                return null;
            },
            _ => Task.CompletedTask,
            NullLog.Instance);

        var result = await relay.SendAsync(new KeySequence("G펜", [0x7C]), "slot1");

        Assert.Equal(SendResult.Sent, result);
        Assert.Equal([0x7C], Assert.Single(sent).VirtualKeys);
    }

    [Fact]
    public async Task 도구_파일을_읽는다()
    {
        var folder = Path.Combine(_root, "settings");
        var filePath = CspSettingsFolder.ToolFilePathIn(folder);
        var menuPath = CspSettingsFolder.MenuShortcutPathIn(folder);
        Directory.CreateDirectory(Path.GetDirectoryName(filePath)!);
        Directory.CreateDirectory(Path.GetDirectoryName(menuPath)!);
        FakeToolFile.CreatePens(filePath);
        FakeToolFile.CreateMenu(menuPath, ("0", 0));
        FakeToolFile.AddStepCommands(menuPath);
        var catalog = new ToolCatalog(NullLog.Instance);
        var view = new ToolListViewModel(catalog);

        await catalog.UseFolderAsync(folder);

        Assert.Single(view.Tools);
        Assert.Equal("", view.ErrorText);
    }
}

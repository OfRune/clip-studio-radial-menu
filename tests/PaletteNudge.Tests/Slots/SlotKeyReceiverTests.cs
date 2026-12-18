using System.IO;
using PaletteNudge.Logging;
using PaletteNudge.Relay;
using PaletteNudge.Settings;
using PaletteNudge.Slots;
using PaletteNudge.Tools;

namespace PaletteNudge.Tests.Slots;

public sealed class SlotKeyReceiverTests : IDisposable
{
    private const int F5 = 0x74;
    private const int F6 = 0x75;

    private readonly string _root = Directory.CreateTempSubdirectory("paletteNudge-test-").FullName;
    private readonly LogService _log;
    private readonly SlotListViewModel _slots;
    private readonly HotkeyService _hotkeys;
    private readonly SlotKeyReceiver _receiver;
    private readonly List<(KeySequence, string)> _sent = [];
    private bool _isMouseDown;
    private int? _takenKey;
    private Func<SendResult> _result = () => SendResult.Sent;

    public SlotKeyReceiverTests()
    {
        _log = new LogService(_root);
        _slots = new SlotListViewModel(
            [
                new SlotSettings
                {
                    No = 1,
                    Key = new SlotKeySettings { Vk = F5 },
                    Link = new SlotLinkSettings { SubtoolUuid = "G", SubtoolName = "G펜" },
                },
                new SlotSettings { No = 2, Key = new SlotKeySettings { Vk = F6 } },
            ],
            _log);
        _slots.UseTools(new KeySequenceBuilder(
            ToolReadResult.Empty with { Tools = [new Tool("T", "펜", [new SubToolGroup("S", "펜", [new SubTool("G", "G펜", 49)])])] },
            menuKeys: null));
        _hotkeys = new HotkeyService((_, key) => key == _takenKey ? 1409 : null, _ => { });
        _receiver = new SlotKeyReceiver(
            _slots,
            _hotkeys,
            () => _isMouseDown,
            (keys, source) =>
            {
                _sent.Add((keys, source));
                return Task.FromResult(_result());
            },
            _log);
    }

    public void Dispose()
    {
        _log.Dispose();
        Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public void CSP가_활성일_때_슬롯_키를_누르면_연결된_키를_한_번_보낸다()
    {
        _hotkeys.OnMessage(1);
        Assert.Empty(_sent);

        _receiver.SetCspActive(true);
        _hotkeys.OnMessage(1);

        var (keys, source) = Assert.Single(_sent);
        Assert.Equal([0x7C], keys.VirtualKeys);
        Assert.Equal("slot1", source);
        Assert.Contains("\"active\":true,\"registeredSlots\":[1,2]", ReadLog());
    }

    [Fact]
    public void 마우스_버튼을_누른_채면_보내지_않고_이유만_남긴다()
    {
        _receiver.SetCspActive(true);
        _isMouseDown = true;
        _hotkeys.OnMessage(1);

        Assert.Empty(_sent);
        Assert.Contains("\"source\":\"slot1\",\"reason\":\"마우스 버튼이 눌려 있음\"", ReadLog());
    }

    [Fact]
    public void 연결이_비어_있으면_보내지_않는다()
    {
        _receiver.SetCspActive(true);
        _hotkeys.OnMessage(2);

        Assert.Empty(_sent);
        Assert.Contains("연결이 비어 있음", ReadLog());
    }

    [Fact]
    public void 쓸_수_없는_연결이면_보내지_않고_이유를_남긴다()
    {
        _receiver.SetCspActive(true);
        _slots.UseTools(null);
        _hotkeys.OnMessage(1);

        Assert.Empty(_sent);
        Assert.Contains("\"source\":\"slot1\",\"reason\":\"CSP의 도구 정보를 아직 읽지 못했습니다\"", ReadLog());
    }

    [Fact]
    public async Task 보내다가_오류가_나도_앱을_끄지_않고_로그에_남긴다()
    {
        _result = () => throw new InvalidOperationException("시험 오류");

        await _receiver.ReceiveAsync(1);

        Assert.Contains("\"kind\":\"error\"", ReadLog());
    }

    [Fact]
    public void 다른_프로그램이_쓰는_키면_슬롯에_알리고_키를_바꾸면_지운다()
    {
        _takenKey = F5;
        _receiver.SetCspActive(true);
        _receiver.SetCspActive(false);
        _receiver.SetCspActive(true);
        var slot = _slots.Slots[0];
        Assert.Contains("다른 프로그램", slot.ProblemText);
        Assert.Equal("", _slots.Slots[1].ProblemText);

        slot.StartCapture();
        slot.Press(0x76, hasModifier: false);

        Assert.Equal("", slot.ProblemText);
        Assert.Equal([1, 2], _hotkeys.Registered);
        Assert.Single(ReadLog().Split("RegisterHotKey").Skip(1));
    }

    private string ReadLog()
    {
        Assert.True(_log.Close(TimeSpan.FromSeconds(30)));
        return File.ReadAllText(Assert.Single(Directory.GetFiles(_root)));
    }
}

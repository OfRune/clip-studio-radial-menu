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
    private const int F8 = 0x77;

    private readonly string _root = Directory.CreateTempSubdirectory("paletteNudge-test-").FullName;
    private readonly LogService _log;
    private readonly SlotListViewModel _slots;
    private readonly HotkeyService _hotkeys;
    private readonly SlotKeyReceiver _receiver;
    private readonly List<(KeySequence, string)> _sent = [];
    private bool _isMouseDown;
    private TimeSpan _now;
    private TimeSpan _sendTakes;
    private bool _isKeyDown;
    private readonly List<int> _checkedKeys = [];
    private TaskCompletionSource _releaseCheck = new();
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
                new SlotSettings
                {
                    No = 3,
                    Key = new SlotKeySettings { Vk = F8 },
                    Link = new SlotLinkSettings { SubtoolUuid = "G", SubtoolName = "G펜" },
                },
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
                _now += _sendTakes;
                return Task.FromResult(_result());
            },
            _log,
            () => _now,
            key =>
            {
                _checkedKeys.Add(key);
                return _isKeyDown;
            },
            _ => _releaseCheck.Task);
    }

    public void Dispose()
    {
        Assert.True(_log.Close(TimeSpan.FromSeconds(30)));
        Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public void CSP가_활성일_때_바로_실행_키를_누르면_연결된_키를_한_번_보낸다()
    {
        _hotkeys.OnMessage(1);
        Assert.Empty(_sent);

        _receiver.SetCspActive(true);
        _hotkeys.OnMessage(1);

        var (keys, source) = Assert.Single(_sent);
        Assert.Equal([0x7C], keys.VirtualKeys);
        Assert.Equal("directKey1", source);
        Assert.Contains("\"active\":true,\"registeredDirectKeys\":[1,3]", ReadLog());
    }

    [Fact]
    public void 마우스_버튼을_누른_채면_보내지_않고_이유만_남긴다()
    {
        _receiver.SetCspActive(true);
        _isMouseDown = true;
        _hotkeys.OnMessage(1);

        Assert.Empty(_sent);
        Assert.Contains("\"source\":\"directKey1\",\"reason\":\"마우스 버튼이 눌려 있음\"", ReadLog());
    }

    [Fact]
    public void 같은_바로_실행_키를_보낸_뒤_잠깐_안에_다시_누르면_보내지_않는다()
    {
        _receiver.SetCspActive(true);
        _hotkeys.OnMessage(1);

        _now = Window - TimeSpan.FromMilliseconds(1);
        _hotkeys.OnMessage(1);
        Assert.Single(_sent);
        Assert.Contains("\"source\":\"directKey1\",\"reason\":\"같은 바로 실행 키를 방금 보냄\"", ReadLog());

        // 건너뛴 눌림은 시간을 새로 재지 않는다. 마지막으로 보낸 때부터 잰다
        _now = Window;
        _hotkeys.OnMessage(1);
        Assert.Equal(2, _sent.Count);
    }

    [Fact]
    public void 그사이_보낼_키_순서가_바뀌었으면_바로_보낸다()
    {
        _receiver.SetCspActive(true);
        _hotkeys.OnMessage(1);

        // 도구 정보를 다시 읽어 G펜의 기준 키가 바뀌었다
        _slots.UseTools(new KeySequenceBuilder(
            ToolReadResult.Empty with { Tools = [new Tool("T", "펜", [new SubToolGroup("S", "펜", [new SubTool("G", "G펜", 50)])])] },
            menuKeys: null));
        _now = TimeSpan.FromMilliseconds(100);
        _hotkeys.OnMessage(1);

        Assert.Equal(2, _sent.Count);
        Assert.NotEqual(_sent[0].Item1.VirtualKeys, _sent[1].Item1.VirtualKeys);
    }

    [Fact]
    public void 보내는_데_시간이_걸리면_다_보낸_때부터_잰다()
    {
        _receiver.SetCspActive(true);
        _sendTakes = TimeSpan.FromSeconds(1);
        _hotkeys.OnMessage(1);

        _now += Window - TimeSpan.FromMilliseconds(1);
        _hotkeys.OnMessage(1);
        Assert.Single(_sent);

        _now += TimeSpan.FromMilliseconds(1);
        _hotkeys.OnMessage(1);
        Assert.Equal(2, _sent.Count);
    }

    [Fact]
    public void 건너뛰는_시간은_보낸_키_수만큼_길어진다()
    {
        // G펜이 기준 서브툴에서 두 칸 뒤라 기준 키와 이동 키 둘, 모두 세 키를 보낸다
        _slots.UseTools(new KeySequenceBuilder(
            ToolReadResult.Empty with
            {
                Tools =
                [
                    new Tool("T", "펜", [new SubToolGroup("S", "펜",
                    [
                        new SubTool("B", "기준", 49), new SubTool("X", "X", 0), new SubTool("G", "G펜", 0),
                        new SubTool("Y", "Y", 0), new SubTool("Z", "Z", 0), new SubTool("W", "W", 0),
                    ])]),
                ],
            },
            menuKeys: null));
        _receiver.SetCspActive(true);
        _hotkeys.OnMessage(1);
        Assert.Equal(3, Assert.Single(_sent).Item1.VirtualKeys.Count);

        _now = SlotKeyReceiver.RepeatWindowPerKey * 3 - TimeSpan.FromMilliseconds(1);
        _hotkeys.OnMessage(1);
        Assert.Single(_sent);

        _now = SlotKeyReceiver.RepeatWindowPerKey * 3;
        _hotkeys.OnMessage(1);
        Assert.Equal(2, _sent.Count);
    }

    [Fact]
    public void 바로_실행_키를_꾹_누르면_뗄_때까지_다시_보내지_않는다()
    {
        _receiver.SetCspActive(true);
        _isKeyDown = true;
        _hotkeys.OnMessage(1);
        Assert.Equal([F5], _checkedKeys);

        // 키 반복 지연(0.5초) 뒤 Windows가 자동 반복을 새로 누른 것으로 알린다
        _now = TimeSpan.FromSeconds(0.5);
        _hotkeys.OnMessage(1);
        Assert.Single(_sent);
        Assert.Contains("\"source\":\"directKey1\",\"reason\":\"바로 실행 키를 누르고 있음\"", ReadLog());

        // 아직 누르고 있으면 다시 확인한다
        var check = _releaseCheck;
        _releaseCheck = new TaskCompletionSource();
        check.SetResult();
        Assert.Equal([F5, F5], _checkedKeys);

        _isKeyDown = false;
        _releaseCheck.SetResult();
        _now = TimeSpan.FromSeconds(1);
        _hotkeys.OnMessage(1);
        Assert.Equal(2, _sent.Count);
    }

    [Fact]
    public void 다른_바로_실행_키는_같은_목표여도_바로_보낸다()
    {
        _receiver.SetCspActive(true);

        _hotkeys.OnMessage(1);
        _hotkeys.OnMessage(3);

        Assert.Equal(["directKey1", "directKey3"], _sent.Select(sent => sent.Item2));
    }

    [Fact]
    public void Windows가_받지_않은_전송은_시간을_재지_않아_바로_다시_보낼_수_있다()
    {
        _receiver.SetCspActive(true);
        _result = () => SendResult.Rejected;
        _hotkeys.OnMessage(1);

        _result = () => SendResult.Sent;
        _now = TimeSpan.FromMilliseconds(100);
        _hotkeys.OnMessage(1);

        Assert.Equal(2, _sent.Count);
    }

    [Fact]
    public void 연결이_없는_키는_받지_않아_CSP가_쓰고_연결하면_받고_연결을_지우면_푼다()
    {
        _receiver.SetCspActive(true);
        Assert.Equal([1, 3], _hotkeys.Registered);

        _slots.Link(_slots.DirectKeys[1], new ToolTreeItem("G펜", "", [], new KeySequence("G펜", [0x7C]), "G"));
        Assert.Equal([1, 2, 3], _hotkeys.Registered.Order());

        _slots.Unlink(_slots.DirectKeys[1]);
        Assert.Equal([1, 3], _hotkeys.Registered.Order());
        _hotkeys.OnMessage(2);
        Assert.Empty(_sent);
    }

    [Fact]
    public void 쓸_수_없는_연결이면_보내지_않고_이유를_남긴다()
    {
        _receiver.SetCspActive(true);
        _slots.UseTools(null);
        _hotkeys.OnMessage(1);

        Assert.Empty(_sent);
        Assert.Contains("\"source\":\"directKey1\",\"reason\":\"CSP의 도구 정보를 아직 읽지 못했습니다. 위의 \\\"도구 정보 다시 읽기\\\"를 누르세요\"", ReadLog());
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
        var slot = _slots.DirectKeys[0];
        Assert.Contains("다른 프로그램", slot.ProblemText);
        Assert.Equal("", _slots.DirectKeys[1].ProblemText);

        slot.Key.StartCapture();
        slot.Key.Press(0x76, hasModifier: false);

        Assert.Equal("", slot.ProblemText);
        Assert.Equal([1, 3], _hotkeys.Registered);
        Assert.Single(ReadLog().Split("RegisterHotKey").Skip(1));
    }

    /// <summary>슬롯 1(G펜, 키 하나)을 보낸 뒤 건너뛰는 시간.</summary>
    private static TimeSpan Window => SlotKeyReceiver.RepeatWindowPerKey * 1;

    private string ReadLog()
    {
        Assert.True(_log.Close(TimeSpan.FromSeconds(30)));
        return File.ReadAllText(Assert.Single(Directory.GetFiles(_root)));
    }
}

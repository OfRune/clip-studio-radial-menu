using System.IO;
using PaletteNudge.Logging;
using PaletteNudge.QuickSlot;
using PaletteNudge.Relay;
using PaletteNudge.Settings;
using PaletteNudge.Slots;

namespace PaletteNudge.Tests.QuickSlot;

/// <summary>원형 퀵슬롯을 열고 고르고 실행하는 흐름(ui-ux FR-037~040, main-app D22).</summary>
public sealed class QuickSlotServiceTests : IDisposable
{
    private const int F5 = 0x74;
    private const int F6 = 0x75;
    private const int F7 = 0x76;

    private readonly string _root = Directory.CreateTempSubdirectory("paletteNudge-test-").FullName;
    private readonly LogService _log;
    private readonly SlotListViewModel _slots;
    private readonly HotkeyService _hotkeys;
    private readonly QuickSlotService _service;
    private readonly FakeView _view = new();
    private readonly HashSet<int> _down = [];
    private readonly List<(string Keys, string Source)> _sent = [];
    private bool _isCspActive = true;
    private bool _isMouseDown;
    private (int X, int Y) _cursor = (500, 500);
    private TimeSpan _now;
    private int? _takenKey;
    private TaskCompletionSource _tick = new();
    private SendResult _result = SendResult.Sent;

    public QuickSlotServiceTests()
    {
        _log = new LogService(_root);
        // 슬롯 1은 슬롯 키 없이 연결만 있고, 슬롯 3은 연결이 없다
        _slots = new SlotListViewModel(
            [
                new SlotSettings { No = 1, Link = Link("Ctrl+F13") },
                new SlotSettings { No = 5, Key = new SlotKeySettings { Vk = F5 }, Link = Link("Ctrl+F14") },
            ],
            _log,
            new SlotKeySettings { Vk = F6 });
        _hotkeys = new HotkeyService((_, key) => key == _takenKey ? 1409 : null, _ => { });
        _service = new QuickSlotService(
            _slots,
            _hotkeys,
            _view,
            new QuickSlotProbes(() => _isCspActive, _down.Contains, () => _isMouseDown, () => _cursor),
            (keys, source) =>
            {
                _sent.Add((keys.Name, source));
                return Task.FromResult(_result);
            },
            _log,
            () => _now,
            _ => _tick.Task);
        _hotkeys.SetActive(true);
    }

    public void Dispose()
    {
        _log.Dispose();
        Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public async Task 누르는_동안_커서_쪽_조각을_강조하고_떼면_그_슬롯을_한_번_실행한다()
    {
        var sent = new List<int>();
        _service.Sent += sent.Add;
        var press = Press();
        Assert.True(_view.IsOpen);
        Assert.Equal((500, 500), _view.OpenedAt);
        Assert.Null(_view.Highlighted);

        MoveTo(500, 350);
        Assert.Equal(1, _view.Highlighted);
        MoveTo(500, 650);
        Assert.Equal(5, _view.Highlighted);
        Assert.Empty(_sent);
        await Release(press);

        Assert.False(_view.IsOpen);
        Assert.Equal([("Ctrl+F14", "quickSlot5")], _sent);
        Assert.Equal([5], sent);
        Assert.Contains("\"state\":\"open\",\"openMs\":0", ReadLog());
        Assert.Contains("\"state\":\"pick\",\"slot\":5,\"releaseDelayMs\":15", ReadLog());
    }

    [Fact]
    public async Task 슬롯_키가_없는_슬롯도_실행한다()
    {
        var press = Press();
        MoveTo(500, 350);
        await Release(press);

        Assert.Equal([("Ctrl+F13", "quickSlot1")], _sent);
    }

    [Theory]
    [InlineData(520, 500, "\"state\":\"cancel\"")]
    [InlineData(650, 500, "\"source\":\"quickSlot3\",\"reason\":\"연결이 비어 있음\"")]
    public async Task 가운데나_연결이_없는_조각에서_떼면_실행하지_않고_닫는다(int x, int y, string log)
    {
        var press = Press();
        MoveTo(x, y);
        await Release(press);

        Assert.Empty(_sent);
        Assert.False(_view.IsOpen);
        Assert.Contains(log, ReadLog());
    }

    [Theory]
    [InlineData(0x10)]
    [InlineData(0x11)]
    [InlineData(0x12)]
    [InlineData(0x5B)]
    [InlineData(0x5C)]
    public async Task 뗄_때_수정키가_눌려_있으면_실행하지_않는다(int modifier)
    {
        var press = Press();
        MoveTo(500, 350);
        _down.Add(modifier);
        await Release(press);

        AssertCanceled("수정키가 눌려 있음");
    }

    [Fact]
    public async Task 마우스_버튼을_누른_채로도_열리지만_뗄_때_눌려_있으면_실행하지_않는다()
    {
        _isMouseDown = true;
        var press = Press();
        Assert.True(_view.IsOpen);
        MoveTo(500, 350);
        await Release(press);

        AssertCanceled("마우스 버튼이 눌려 있음");
    }

    [Fact]
    public async Task 화면_가장자리에서_밀린_원은_커서를_움직이기_전에는_고르지_않는다()
    {
        _view.Circle = new QuickSlotCircle(650, 500, 80);
        var press = Press();
        MoveTo(500 + QuickSlotService.StartDistance - 1, 500);
        Assert.Null(_view.Highlighted);
        MoveTo(500 + QuickSlotService.StartDistance, 500);
        Assert.Equal(7, _view.Highlighted);
        MoveTo(500, 500);
        Assert.Equal(7, _view.Highlighted);
        await Release(press);

        AssertCanceled("연결이 비어 있음");
    }

    [Fact]
    public async Task 열린_동안_CSP가_활성에서_벗어나면_닫고_누른_채_돌아와도_다시_열지_않는다()
    {
        var press = Press();
        MoveTo(500, 350);
        _isCspActive = false;
        Tick();
        Assert.False(_view.IsOpen);

        _isCspActive = true;
        _hotkeys.OnMessage(QuickSlotService.HotkeyId);
        Tick();
        Assert.Equal((false, 1), (_view.IsOpen, _view.OpenCount));
        await Release(press);

        AssertCanceled("CSP가 활성 창이 아님");
        Assert.True((_ = Press()) is not null && _view.IsOpen);
    }

    [Fact]
    public async Task 떼는_순간_CSP가_활성이_아니면_실행하지_않고_처음부터_아니면_열지_않는다()
    {
        var press = Press();
        MoveTo(500, 350);
        _isCspActive = false;
        await Release(press);
        AssertCanceled("CSP가 활성 창이 아님");

        await Press();
        Assert.Equal(1, _view.OpenCount);
    }

    [Fact]
    public async Task 열린_동안_연결을_바꿔도_연_순간의_연결을_실행하고_다음에_열_때_반영한다()
    {
        var press = Press();
        MoveTo(500, 350);
        _slots.ApplyLinks([new SlotSettings { No = 1, Link = Link("Ctrl+F20") }]);
        Assert.Equal("Ctrl+F13", _view.Targets[0].Label);
        await Release(press);
        Assert.Equal(["Ctrl+F13"], _sent.Select(sent => sent.Keys));

        _cursor = (500, 500);
        press = Press();
        Assert.Equal("Ctrl+F20", _view.Targets[0].Label);
        await Release(press);
    }

    [Fact]
    public async Task 누르고_있는_동안의_반복_신호와_슬롯_키_신호로는_다시_열지_않는다()
    {
        var press = Press();
        _hotkeys.OnMessage(QuickSlotService.HotkeyId);
        _hotkeys.OnMessage(5);
        Assert.Equal(1, _view.OpenCount);
        await Release(press);
    }

    [Fact]
    public async Task 보내지_못하면_보냈다고_알리지_않는다()
    {
        var sent = 0;
        _service.Sent += _ => sent++;
        _result = SendResult.NotActive;
        var press = Press();
        MoveTo(500, 350);
        await Release(press);

        Assert.Equal((1, 0), (_sent.Count, sent));
    }

    [Fact]
    public async Task 여는_데_실패해도_앱이_꺼지지_않고_다음에_다시_열_수_있다()
    {
        _view.Error = new InvalidOperationException();
        await Press();
        Assert.Contains(nameof(QuickSlotService), ReadLog());

        _view.Error = null;
        var press = Press();
        Assert.True(_view.IsOpen);
        await Release(press);
    }

    [Fact]
    public void 퀵슬롯_키를_바꾸거나_지우면_등록도_바뀌고_등록하지_못하면_칸에_알린다()
    {
        Assert.Contains(QuickSlotService.HotkeyId, _hotkeys.Registered);

        _slots.QuickSlotKey.Clear();
        Assert.DoesNotContain(QuickSlotService.HotkeyId, _hotkeys.Registered);

        _takenKey = F7;
        _slots.QuickSlotKey.StartCapture();
        _slots.QuickSlotKey.Press(F7, hasModifier: false);
        Assert.Equal("다른 프로그램이 이 키를 쓰고 있습니다", _slots.QuickSlotKey.ProblemText);
        Assert.All(_slots.Slots, slot => Assert.False(slot.IsKeyTaken));
    }

    private Task Press()
    {
        _down.Add(F6);
        return _service.ReceiveAsync(QuickSlotService.HotkeyId);
    }

    private void MoveTo(int x, int y)
    {
        _cursor = (x, y);
        Tick();
    }

    /// <summary>확인 간격이 한 번 지난다.</summary>
    private void Tick()
    {
        _now += QuickSlotService.CheckInterval;
        var tick = _tick;
        _tick = new TaskCompletionSource();
        tick.SetResult();
    }

    private Task Release(Task press)
    {
        _down.Remove(F6);
        Tick();
        return press;
    }

    private void AssertCanceled(string reason)
    {
        Assert.Empty(_sent);
        Assert.False(_view.IsOpen);
        Assert.Contains($"\"reason\":\"{reason}\"", ReadLog());
    }

    private string ReadLog()
    {
        Assert.True(_log.Close(TimeSpan.FromSeconds(30)));
        return File.ReadAllText(Assert.Single(Directory.GetFiles(_root)));
    }

    private static SlotLinkSettings Link(string keys) => new() { Type = SlotLinkSettings.KeysType, Label = keys, Keys = keys };

    private sealed class FakeView : IQuickSlotView
    {
        public QuickSlotCircle Circle { get; set; } = new(500, 500, 80);

        public Exception? Error { get; set; }

        public bool IsOpen { get; private set; }

        public int OpenCount { get; private set; }

        public (int X, int Y) OpenedAt { get; private set; }

        public int? Highlighted { get; private set; }

        public IReadOnlyList<QuickSlotTarget> Targets { get; private set; } = [];

        public QuickSlotCircle Open(IReadOnlyList<QuickSlotTarget> targets, (int X, int Y) cursor)
        {
            if (Error is not null)
            {
                throw Error;
            }

            (IsOpen, OpenedAt, Highlighted, Targets) = (true, cursor, null, targets);
            OpenCount++;
            return Circle;
        }

        public void Highlight(int? number) => Highlighted = number;

        public void Hide() => IsOpen = false;
    }
}

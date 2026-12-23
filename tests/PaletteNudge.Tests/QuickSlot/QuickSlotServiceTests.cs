using System.IO;
using PaletteNudge.Logging;
using PaletteNudge.QuickSlot;
using PaletteNudge.Presets;
using PaletteNudge.Relay;
using PaletteNudge.Settings;
using PaletteNudge.Slots;

namespace PaletteNudge.Tests.QuickSlot;

/// <summary>원형 퀵슬롯을 열고 고르고 실행하는 흐름(ui-ux FR-037~040, FR-050, FR-051, FR-053, FR-054, main-app D22).</summary>
public sealed class QuickSlotServiceTests : IDisposable
{
    private const int F5 = 0x74;
    private const int F6 = 0x75;
    private const int F7 = 0x76;

    private readonly string _root = Directory.CreateTempSubdirectory("paletteNudge-test-").FullName;
    private readonly LogService _log;
    private readonly SlotListViewModel _slots;
    private readonly PresetListViewModel _presets;
    private readonly HotkeyService _hotkeys;
    private readonly QuickSlotService _service;
    private readonly FakeView _view = new();
    private readonly HashSet<int> _down = [];
    private readonly List<(string Keys, string Source)> _sent = [];
    private readonly List<((int X, int Y) Point, bool IsColorReady)> _clicks = [];
    private (KeySequence? Keys, string Problem) _colorKeys = (new KeySequence("화면색 추출", ['K']), "");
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
        // 세트 2에는 슬롯 1만, 세트 3에는 슬롯 3만 있다
        _presets = new PresetListViewModel(
            [
                new PresetSettings { Name = "세트 1", Slots = _slots.LinksToSettings() },
                new PresetSettings { Name = "세트 2", Slots = [new SlotSettings { No = 1, Link = Link("Ctrl+F21") }] },
                new PresetSettings { Name = "세트 3", Slots = [new SlotSettings { No = 3, Link = Link("Ctrl+F23") }] },
            ],
            "세트 1",
            _slots,
            _ => true);
        _hotkeys = new HotkeyService((_, key) => key == _takenKey ? 1409 : null, _ => { });
        var probes = new QuickSlotProbes(() => _isCspActive, _down.Contains, () => _isMouseDown, () => _cursor);
        _service = new QuickSlotService(
            _slots,
            _presets,
            _hotkeys,
            _view,
            probes,
            new ColorPickService(
                () => _colorKeys,
                probes,
                (keys, source) =>
                {
                    _sent.Add((keys.Name, source));
                    return Task.FromResult(_result);
                },
                point =>
                {
                    _clicks.Add((point, _view.IsColorReady));
                    return null;
                },
                _ => _tick.Task,
                _log),
            (keys, source) =>
            {
                _sent.Add((keys.Name, source));
                return Task.FromResult(_result);
            },
            _log,
            () => _now,
            _ => _tick.Task);
        // 앱에서는 SlotKeyReceiver가 등록한다
        _hotkeys.SetKey(5, F5);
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
        _now += QuickSlotService.ToggleLimit;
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
        _view.Circle = new QuickSlotCircle(650, 500, 80, 180);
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
        MoveTo(500, 350);
        await Release(press);
    }

    [Fact]
    public async Task 누르고_있는_동안의_반복_신호와_슬롯_키_신호로는_다시_열지_않는다()
    {
        var press = Press();
        _hotkeys.OnMessage(QuickSlotService.HotkeyId);
        _hotkeys.OnMessage(5);
        Assert.Equal((true, 1), (_view.IsOpen, _view.OpenCount));
        _now += QuickSlotService.ToggleLimit;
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
        MoveTo(500, 350);
        await Release(press);
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(1, false)]
    public void 가운데에서_300밀리초_안에_떼면_열어_두고_넘으면_닫는다(int extraMs, bool stays)
    {
        var press = Press();
        // 뗀 것을 알아낼 때까지 확인 간격이 한 번 지난다
        _now += QuickSlotService.ToggleLimit - QuickSlotService.CheckInterval + TimeSpan.FromMilliseconds(extraMs);
        _ = Release(press);

        Assert.Equal((stays, !stays), (_view.IsOpen, press.IsCompleted));
        Assert.Contains(stays ? "\"state\":\"stay\"" : "\"state\":\"cancel\"", ReadLog());
    }

    [Fact]
    public async Task 조각을_고르고_짧게_떼면_열어_두지_않고_실행한다()
    {
        var press = Press();
        MoveTo(500, 350);
        await Release(press);

        Assert.Equal((false, 1), (_view.IsOpen, _sent.Count));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task 가운데에서_짧게_떼도_수정키나_마우스_버튼이_눌려_있으면_닫는다(bool isModifier)
    {
        var press = Press();
        _isMouseDown = !isModifier;
        if (isModifier)
        {
            _down.Add(0x11);
        }

        await Release(press);

        Assert.False(_view.IsOpen);
        Assert.Empty(_sent);
    }

    [Fact]
    public async Task 열어_둔_원의_조각을_짧게_누르면_연_순간의_연결을_실행하고_닫는다()
    {
        var press = Stay();
        _slots.ApplyLinks([new SlotSettings { No = 1, Link = Link("Ctrl+F20") }]);
        MoveTo(500, 350);
        Assert.Equal(1, _view.Highlighted);

        Click(1, 1, 100);
        await press;

        Assert.Equal([("Ctrl+F13", "quickSlot1")], _sent);
        Assert.False(_view.IsOpen);
    }

    [Theory]
    [InlineData(1, false, "\"state\":\"pick\",\"slot\":1", "run")]
    [InlineData(3, false, "\"state\":\"empty\",\"slot\":3", "cancel")]
    [InlineData(1, true, "\"reason\":\"수정키가 눌려 있음\"", "cancel")]
    public async Task 열어_둔_원의_조각을_눌러_닫으면_고른_것과_닫힌_이유를_로그에_남긴다(int number, bool isModifierDown, string picked, string reason)
    {
        var press = Stay();
        if (isModifierDown)
        {
            _down.Add(0x12);
        }

        Click(number, number, 100);
        await press;

        var log = ReadLog();
        Assert.Contains(picked, log);
        Assert.Contains($"\"state\":\"close\",\"reason\":\"{reason}\"", log);
    }

    [Fact]
    public void 가운데를_누르면_닫지도_실행하지도_않는다()
    {
        var press = Stay();

        Click(null, null, 100);
        Tick();

        Assert.Equal((true, false), (_view.IsOpen, press.IsCompleted));
        Assert.Empty(_sent);
    }

    [Theory]
    [InlineData(180, 9, false)]
    [InlineData(180, 10, true)]
    [InlineData(372, 19, false)] // 화면 배율 200%
    [InlineData(372, 20, true)]
    public async Task 누른_지점에서_10픽셀_넘게_움직이면_바로_끌기이고_아니면_오래_눌러도_실행한다(int outerRadius, int distance, bool isDrag)
    {
        _view.Circle = new QuickSlotCircle(500, 500, 80, outerRadius);
        var press = Stay();
        _cursor = At(1);
        _view.Press(1);
        _now += TimeSpan.FromSeconds(3);
        Tick();
        Assert.Null(_view.Dragged);

        MoveTo(At(1).X, At(1).Y - distance);
        Assert.Equal(isDrag ? 1 : null, _view.Dragged);
        Assert.Equal(isDrag ? (0, -distance) : (0, 0), _view.DragMoved);
        _view.Release();
        Tick();

        Assert.Equal(isDrag, _view.IsOpen);
        Assert.Equal(isDrag ? 0 : 1, _sent.Count);
        if (!isDrag)
        {
            await press;
        }
    }

    [Fact]
    public void 확인_간격보다_빨리_끌어_놓아도_맞바꾼다()
    {
        _ = Stay();
        _cursor = At(1);
        _view.Press(1);
        _cursor = At(5);
        _view.Release();
        Tick();

        Assert.Equal((true, null), (_view.IsOpen, _view.Dragged));
        Assert.Equal(("Ctrl+F14", "Ctrl+F13"), (_slots.Slots[0].Label, _slots.Slots[4].Label));
        Assert.Empty(_sent);
    }

    [Fact]
    public void 키를_누르는_동안_원_위를_누른_것은_열어_둔_뒤에_실행하지_않는다()
    {
        var press = Press();
        _view.Press(1);
        _ = Release(press);
        _cursor = (500, 350);
        _view.Release();
        Tick();

        Assert.True(_view.IsOpen);
        Assert.Empty(_sent);
    }

    [Fact]
    public async Task 조각을_뗀_뒤_버튼_상태가_늦게_풀려도_실행하고_계속_눌려_있으면_실행하지_않는다()
    {
        var press = Stay();
        _cursor = (500, 350);
        _isMouseDown = true;
        Tick();
        Click(1, 1, 100);
        Assert.True(_view.IsOpen);
        _isMouseDown = false;
        Tick();
        await press;
        Assert.Single(_sent);

        _sent.Clear();
        _cursor = (500, 500);
        press = Stay();
        _cursor = (500, 350);
        _isMouseDown = true;
        Tick();
        Click(1, 1, 100);
        _now += QuickSlotService.ButtonReleaseWait;
        Tick();
        await press;
        AssertCanceled("마우스 버튼이 눌려 있음");
    }

    [Fact]
    public async Task 열어_둔_원에서_조각을_뗄_때_수정키가_눌려_있으면_실행하지_않고_닫는다()
    {
        var press = Stay();
        _down.Add(0x12);
        Click(3, 3, 100);
        await press;

        AssertCanceled("수정키가 눌려 있음");
    }

    [Fact]
    public async Task 열어_둔_원의_빈_조각을_누르면_닫은_뒤_그_번호를_알리고_연결이_있는_조각은_알리지_않는다()
    {
        var clicked = new List<(int, bool)>();
        _service.EmptyClicked += number => clicked.Add((number, _view.IsOpen));
        var press = Stay();
        Click(1, 1, 100);
        await press;
        Assert.Empty(clicked);

        press = Stay();
        Click(3, 3, 100);
        await press;

        Assert.Equal([(3, false)], clicked);
        Assert.Single(_sent);
    }

    [Fact]
    public async Task 열어_둔_원에서_키를_다시_누르면_닫고_그_키를_뗄_때까지_다시_열지_않는다()
    {
        var press = Stay();
        _down.Add(F6);
        _hotkeys.OnMessage(QuickSlotService.HotkeyId);
        Tick();
        Assert.False(_view.IsOpen);
        _hotkeys.OnMessage(QuickSlotService.HotkeyId);
        Tick();
        Assert.Equal((false, 1), (_view.IsOpen, _view.OpenCount));
        await Release(press);

        Assert.Empty(_sent);
        _ = Press();
        Assert.True(_view.IsOpen);
        Assert.Contains("\"state\":\"close\",\"reason\":\"again\"", ReadLog());
    }

    [Theory]
    [InlineData("outside")]
    [InlineData("slotKey")]
    [InlineData("inactive")]
    public async Task 원_바깥을_누르거나_슬롯_키를_누르거나_CSP가_활성에서_벗어나면_실행하지_않고_닫는다(string reason)
    {
        var press = Stay();
        _cursor = (900, 500);
        Tick();
        Assert.Equal((true, null), (_view.IsOpen, _view.Highlighted));

        _isMouseDown = reason == "outside";
        _isCspActive = reason != "inactive";
        if (reason == "slotKey")
        {
            _hotkeys.OnMessage(5);
        }

        Tick();
        await press;

        Assert.Empty(_sent);
        Assert.False(_view.IsOpen);
        Assert.Contains($"\"state\":\"close\",\"reason\":\"{reason}\"", ReadLog());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task 원에서_세트를_넘기면_닫지_않고_조각과_실행_대상이_새_세트로_바뀐다(bool stays)
    {
        var saves = 0;
        _presets.Changed += (_, _) => saves++;
        var registered = _hotkeys.Registered.ToArray();
        var press = stays ? Stay() : Press();

        _view.Move(1);
        Tick();

        Assert.Equal((true, "세트 2", "세트 2", 1), (_view.IsOpen, _presets.ActiveName, _view.Sets?.Active, saves));
        Assert.Equal(["Ctrl+F21", "", ""], _view.Targets.Take(3).Select(target => target.Label));
        Assert.Equal(registered, _hotkeys.Registered);
        Assert.Empty(_sent);

        MoveTo(500, 350);
        if (stays)
        {
            Click(1, 1, 100);
        }
        else
        {
            _ = Release(press);
        }

        await press;
        Assert.Equal([("Ctrl+F21", "quickSlot1")], _sent);
        Assert.Equal("세트 2", _presets.ActiveName);
        Assert.Contains("\"by\":\"preset\"", ReadLog());
    }

    [Fact]
    public void 이전과_다음은_끝에서_반대쪽_끝으로_가고_목록에서도_고를_수_있다()
    {
        _ = Stay();
        _view.Move(-1);
        Assert.Equal("세트 3", _view.Sets?.Active);
        _view.Move(1);
        Assert.Equal("세트 1", _view.Sets?.Active);
        _view.PickSet("세트 2");
        Assert.Equal("세트 2", _view.Sets?.Active);
        Assert.Equal(["세트 1", "세트 2", "세트 3"], _view.Sets?.Names);
    }

    [Fact]
    public void 세트가_그대로면_설정_창에서_바꾼_연결을_원에_반영하지_않는다()
    {
        _ = Stay();
        _slots.ApplyLinks([new SlotSettings { No = 1, Link = Link("Ctrl+F20") }]);

        _view.PickSet("세트 1");
        Assert.Equal("Ctrl+F13", _view.Targets[0].Label);

        _presets.Apply("세트 3");
        _presets.Delete();
        _presets.Delete();
        _view.Move(1);
        Assert.Equal("Ctrl+F13", _view.Targets[0].Label);
    }

    [Fact]
    public async Task 원이_닫혀_있으면_세트를_넘기지_않는다()
    {
        var press = Stay();
        _isCspActive = false;
        Tick();
        await press;

        _view.Move(1);

        Assert.Equal("세트 1", _presets.ActiveName);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task 세트_목록을_펼친_동안은_목록_아래의_조각을_고르지_않는다(bool stays)
    {
        var press = stays ? Stay() : Press();
        _view.IsListOpen = true;
        MoveTo(500, 650);
        Assert.Null(_view.Highlighted);
        _view.IsListOpen = false;
        Tick();
        Assert.Equal(5, _view.Highlighted);

        _view.IsListOpen = true;
        Tick();
        _now += QuickSlotService.ToggleLimit;
        if (!stays)
        {
            await Release(press);
        }

        Assert.Empty(_sent);
        Assert.Equal(stays, _view.IsOpen);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task 조각을_끌어_다른_조각에_놓으면_연결만_맞바꾸고_저장하며_원은_남는다(bool stays)
    {
        _slots.Slots[0].Label = "내 펜";
        var saves = 0;
        _presets.Changed += (_, _) => saves++;
        var registered = _hotkeys.Registered.ToArray();
        var press = stays ? Stay() : Press();

        Drag(1, At(5));
        Assert.Equal((5, 0), (_view.Highlighted, saves));
        Drop();

        Assert.Equal((true, null, 1), (_view.IsOpen, _view.Dragged, saves));
        Assert.Equal(("Ctrl+F14", "내 펜"), (_view.Targets[0].Label, _view.Targets[4].Label));
        Assert.Equal([1, 2, 3, 4, 5, 6, 7, 8], _view.Targets.Select(target => target.Number));
        Assert.Equal(("Ctrl+F14", "내 펜"), (_slots.Slots[0].Label, _slots.Slots[4].Label));
        Assert.Equal((null, F5), (_slots.Slots[0].VirtualKey, _slots.Slots[4].VirtualKey));
        Assert.Equal("Ctrl+F14", _presets.Saved[0].Slots.Single(slot => slot.No == 1).Link?.Keys);
        Assert.Equal(registered, _hotkeys.Registered);
        Assert.Empty(_sent);

        if (stays)
        {
            Click(1, 1, 100);
        }
        else
        {
            MoveTo(500, 350);
            _ = Release(press);
        }

        await press;
        Assert.Equal([("Ctrl+F14", "quickSlot1")], _sent);
        Assert.Contains("\"by\":\"user\"", ReadLog());
    }

    [Fact]
    public void 빈_조각에_놓으면_옮기고_원을_연_뒤_설정_창에서_바꾼_다른_조각은_그대로_둔다()
    {
        _ = Stay();
        _slots.Unlink(_slots.Slots[4]);

        Drag(1, At(3));
        Drop();

        Assert.Equal(["", "", "Ctrl+F13", "", "Ctrl+F14"], _view.Targets.Take(5).Select(target => target.Label));
        Assert.Null(_slots.Slots[0].Link);
    }

    [Theory]
    [InlineData(530, 370)] // 원래 조각
    [InlineData(500, 500)] // 가운데
    [InlineData(900, 500)] // 원 밖
    public void 원래_조각이나_가운데나_원_밖에_놓으면_바꾸지도_닫지도_않는다(int x, int y)
    {
        _ = Stay();

        Drag(1, (x, y));
        Drop();

        Assert.Equal((true, null), (_view.IsOpen, _view.Dragged));
        AssertNotSwapped();
    }

    [Theory]
    [InlineData("release")]
    [InlineData("again")]
    [InlineData("slotKey")]
    [InlineData("inactive")]
    public async Task 끄는_도중_원이_닫히면_순서도_바꾸지_않고_실행하지도_않는다(string reason)
    {
        var press = reason == "release" ? Press() : Stay();
        Drag(1, At(5));

        switch (reason)
        {
            case "release":
                // 버튼 상태로 막힌 것이 아니라 끌기라서 취소되는지 본다
                _isMouseDown = false;
                _ = Release(press);
                break;
            case "inactive":
                _isCspActive = false;
                break;
            default:
                _hotkeys.OnMessage(reason == "again" ? QuickSlotService.HotkeyId : 5);
                break;
        }

        Tick();
        await press;
        Assert.Equal((false, null), (_view.IsOpen, _view.Dragged));
        Drop();
        AssertNotSwapped();
    }

    [Fact]
    public void 떼기_전에_누름이_끊기면_취소하고_끄는_동안에는_세트를_넘기지_않는다()
    {
        _ = Stay();
        Drag(1, At(5));
        _view.Move(1);
        Assert.Equal("세트 1", _presets.ActiveName);

        _view.LosePress();
        Assert.Null(_view.Dragged);
        Drop();
        AssertNotSwapped();

        _view.Move(1);
        Assert.Equal("세트 2", _presets.ActiveName);
    }

    [Fact]
    public void 누른_것이_버튼_상태에_늦게_나타나도_밖으로_끄는_것을_바깥_누름으로_보지_않는다()
    {
        _ = Stay();
        _cursor = At(1);
        _view.Press(1);
        _cursor = (900, 500);
        _isMouseDown = true;
        Tick();

        Assert.True(_view.IsOpen);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void 색을_떼면_표시를_지우고_단축키를_보낸_뒤_그_자리를_한_번_클릭하며_원은_남는다(bool stays)
    {
        _ = stays ? Stay() : Press();
        _view.PressColor();
        MoveTo(500, 350);
        Assert.Null(_view.Highlighted);
        Assert.Empty(_sent);

        _view.PickColor(510, 520);
        Assert.Equal([("화면색 추출", "quickSlotColor")], _sent);
        Assert.Equal((false, 0), (_view.IsColorReady, _clicks.Count));
        TickUntil(() => _clicks.Count > 0);
        Assert.Equal([((510, 520), false)], _clicks);

        // 앱이 보낸 클릭이 원 창에 와도 다시 고르지 않는다
        _view.PickColor(510, 520);
        TickUntil(() => _view.IsColorReady);
        Tick();
        Assert.True(_view.IsOpen);
        Assert.Single(_clicks);
        Assert.Single(_sent);
        Assert.Contains("\"state\":\"color\"", ReadLog());
    }

    [Fact]
    public void 색상만_바꾸고_떼면_아무것도_보내지_않고_원도_남는다()
    {
        _ = Stay();
        _view.PressColor();
        MoveTo(500, 350);
        Assert.Null(_view.Highlighted);

        _view.ReleaseHue();
        Tick();
        Assert.Equal((true, true, ""), (_view.IsOpen, _view.IsColorReady, _view.ColorProblem));
        Assert.Equal(1, _view.Highlighted);
        Assert.Empty(_sent);
        Assert.Empty(_clicks);
    }

    [Fact]
    public async Task 세트_줄_위에서_누르면_원이_남고_키를_떼도_조각을_실행하지_않는다()
    {
        var row = (500, 500 + 208);
        _ = Stay();
        _cursor = row;
        _isMouseDown = true;
        Tick();
        Assert.True(_view.IsOpen);
        Assert.Null(_view.Highlighted);
        _isMouseDown = false;
        Tick();
        Assert.True(_view.IsOpen);

        _hotkeys.OnMessage(QuickSlotService.HotkeyId);
        Tick();
        Assert.False(_view.IsOpen);
        await Task.Yield();
        Assert.Empty(_sent);
    }

    [Fact]
    public void 단축키가_없으면_색을_보내지_않고_이유를_보인다()
    {
        _colorKeys = (null, "단축키 없음");
        _ = Stay();
        _view.PressColor();
        _view.PickColor(510, 520);
        Tick();

        Assert.Contains("단축키 없음", _view.ColorProblem);
        Assert.Empty(_sent);
        Assert.Empty(_clicks);
        Assert.True(_view.IsOpen);
    }

    [Theory]
    [InlineData("held")]
    [InlineData("again")]
    [InlineData("inactive")]
    public async Task 색을_고르는_도중_원이_닫히면_색을_보내지_않는다(string reason)
    {
        var press = reason == "held" ? Press() : Stay();
        _view.PressColor();
        MoveTo(500, 350);
        _isCspActive = reason != "inactive";
        if (reason == "again")
        {
            _hotkeys.OnMessage(QuickSlotService.HotkeyId);
        }

        if (reason == "held")
        {
            _ = Release(press);
        }

        Tick();
        await press;
        Assert.False(_view.IsOpen);

        _view.PickColor(510, 520);
        Tick();
        Assert.Empty(_sent);
        Assert.Empty(_clicks);
    }

    [Fact]
    public async Task 단축키를_보낸_뒤_원이_닫히면_다시_열려도_클릭하지_않는다()
    {
        var press = Stay();
        _view.PressColor();
        _view.PickColor(510, 520);
        _hotkeys.OnMessage(QuickSlotService.HotkeyId);
        Tick();
        await press;
        _cursor = (500, 500);
        _ = Stay();
        TickUntil(() => _view.IsColorReady);

        Assert.Empty(_clicks);
        Assert.Contains("\"reason\":\"원이 닫힘\"", ReadLog());
    }

    [Fact]
    public void 색_영역을_누른_채_밖으로_끌어도_원을_닫지_않는다()
    {
        _ = Stay();
        _cursor = (900, 500);
        _view.PressColor();
        _isMouseDown = true;
        Tick();

        Assert.True(_view.IsOpen);
    }

    [Fact]
    public void 원_안에서_눌러_밖으로_끌면_닫지_않는다()
    {
        _ = Stay();
        _isMouseDown = true;
        MoveTo(500, 350);
        MoveTo(900, 500);

        Assert.True(_view.IsOpen);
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

    /// <summary>기다린 뒤에 이어지는 일은 다른 스레드에서 조금 늦게 돌 수 있어, 끝날 때까지 간격을 지나게 한다.</summary>
    private void TickUntil(Func<bool> isDone) => Assert.True(SpinWait.SpinUntil(
        () =>
        {
            Tick();
            Thread.Sleep(1);
            return isDone();
        },
        TimeSpan.FromSeconds(5)));

    private Task Release(Task press)
    {
        _down.Remove(F6);
        Tick();
        return press;
    }

    /// <summary>가운데에서 짧게 눌렀다 떼어 원을 열어 둔다.</summary>
    /// <returns>원이 닫히면 끝나는 작업.</returns>
    private Task Stay()
    {
        var press = Press();
        _ = Release(press);
        Assert.True(_view.IsOpen);
        return press;
    }

    /// <summary>조각 한가운데의 커서 위치. 번호가 없으면 원의 가운데.</summary>
    private static (int X, int Y) At(int? number)
    {
        var angle = ((number ?? 0) - 1) * Math.PI / 4;
        return number is null ? (500, 500) : ((int)(500 + 130 * Math.Sin(angle)), (int)(500 - 130 * Math.Cos(angle)));
    }

    /// <summary>조각을 누른 채 커서를 옮긴다.</summary>
    private void Drag(int from, (int X, int Y) to)
    {
        _cursor = At(from);
        _view.Press(from);
        _isMouseDown = true;
        Tick();
        MoveTo(to.X, to.Y);
        Assert.Equal(from, _view.Dragged);
    }

    private void Drop()
    {
        _isMouseDown = false;
        _view.Release();
        Tick();
    }

    private void Click(int? pressed, int? released, int ms)
    {
        _cursor = At(pressed);
        _view.Press(pressed);
        _now += TimeSpan.FromMilliseconds(ms);
        _cursor = At(released);
        _view.Release();
        Tick();
    }

    private void AssertNotSwapped()
    {
        Assert.Equal(("Ctrl+F13", "Ctrl+F14"), (_slots.Slots[0].Label, _slots.Slots[4].Label));
        Assert.Empty(_sent);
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
        public QuickSlotCircle Circle { get; set; } = new(500, 500, 80, 180);

        public event Action<int?>? Pressed;

        public event Action? Released;

        public event Action? PressLost;

        public event Action? ColorPressed;

        public event Action<(int X, int Y)?>? ColorPicked;

        public bool IsColorReady { get; private set; } = true;

        public string ColorProblem { get; private set; } = "";

        public int? Dragged { get; private set; }

        public (int X, int Y) DragMoved { get; private set; }

        public event Action<int>? SetMoved;

        public event Action<string>? SetPicked;

        public bool IsListOpen { get; set; }

        public QuickSlotSets? Sets { get; private set; }

        public Exception? Error { get; set; }

        public bool IsOpen { get; private set; }

        public int OpenCount { get; private set; }

        public (int X, int Y) OpenedAt { get; private set; }

        public int? Highlighted { get; private set; }

        public IReadOnlyList<QuickSlotTarget> Targets { get; private set; } = [];

        public QuickSlotCircle Open(IReadOnlyList<QuickSlotTarget> targets, QuickSlotSets sets, (int X, int Y) cursor)
        {
            if (Error is not null)
            {
                throw Error;
            }

            (IsOpen, OpenedAt, Highlighted) = (true, cursor, null);
            Show(targets, sets);
            OpenCount++;
            return Circle;
        }

        public void Show(IReadOnlyList<QuickSlotTarget> targets, QuickSlotSets sets) => (Targets, Sets) = (targets, sets);

        public void Move(int step) => SetMoved?.Invoke(step);

        public void PickSet(string name) => SetPicked?.Invoke(name);

        public void ShowDrag(int? number, (int X, int Y) moved) => (Dragged, DragMoved) = (number, moved);

        public void Highlight(int? number) => Highlighted = number;

        public void SetColorReady(bool isReady) => IsColorReady = isReady;

        public void ShowColorProblem(string text) => ColorProblem = text;

        public void PressColor() => ColorPressed?.Invoke();

        public void PickColor(int x, int y) => ColorPicked?.Invoke((x, y));

        public void ReleaseHue() => ColorPicked?.Invoke(null);

        public void Hide() => IsOpen = false;

        public void Press(int? number) => Pressed?.Invoke(number);

        public void Release() => Released?.Invoke();

        public void LosePress() => PressLost?.Invoke();
    }
}

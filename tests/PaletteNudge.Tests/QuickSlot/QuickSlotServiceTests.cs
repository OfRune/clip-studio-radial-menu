using System.IO;
using PaletteNudge.Logging;
using PaletteNudge.QuickSlot;
using PaletteNudge.Presets;
using PaletteNudge.Relay;
using PaletteNudge.Settings;
using PaletteNudge.Slots;

namespace PaletteNudge.Tests.QuickSlot;

/// <summary>원형 퀵슬롯을 열고 고르고 실행하는 흐름(ui-ux FR-037~040, FR-050, FR-051, FR-053, main-app D22, D45).</summary>
public sealed class QuickSlotServiceTests : IDisposable
{
    private const int F5 = 0x74;
    private const int F6 = 0x75;
    private const int F7 = 0x76;
    private const int F8 = 0x77;

    /// <summary>세트 1과 세트 2의 세트 키 등록 번호. 바로 실행 키가 1~8을 쓴다.</summary>
    private const int Set1 = 9;
    private const int Set2 = 10;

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
        // 바로 실행 키 5는 세트 1의 슬롯 5와 같은 것을 보낸다. 세트 1의 슬롯 3은 연결이 없다
        _slots = new SlotListViewModel(
            [
                new SlotSettings { No = 5, Key = new SlotKeySettings { Vk = F5 }, Link = Link("Ctrl+F14") },
            ],
            _log);
        // 세트 2에는 슬롯 1만, 세트 3에는 슬롯 3만 있고 세트 3은 세트 키가 없다
        _presets = new PresetListViewModel(
            [
                new PresetSettings { Name = "세트 1", Key = new SlotKeySettings { Vk = F6 }, Slots = [new SlotSettings { No = 1, Link = Link("Ctrl+F13") }, new SlotSettings { No = 5, Link = Link("Ctrl+F14") }] },
                new PresetSettings { Name = "세트 2", Key = new SlotKeySettings { Vk = F7 }, Slots = [new SlotSettings { No = 1, Link = Link("Ctrl+F21") }] },
                new PresetSettings { Name = "세트 3", Slots = [new SlotSettings { No = 3, Link = Link("Ctrl+F23") }] },
            ],
            _slots,
            _ => true);
        _hotkeys = new HotkeyService((_, key) => key == _takenKey ? 1409 : null, _ => { });
        var probes = new QuickSlotProbes(() => _isCspActive, _down.Contains, () => _isMouseDown, () => _cursor);
        _service = new QuickSlotService(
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
        Assert.True(_log.Close(TimeSpan.FromSeconds(30)));
        Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public async Task 누르는_동안_커서_쪽_조각을_강조하고_떼면_그_슬롯을_한_번_실행한다()
    {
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
        Assert.Contains("\"state\":\"open\",\"preset\":\"세트 1\",\"openMs\":0", ReadLog());
        Assert.Contains("\"state\":\"pick\",\"slot\":5,\"releaseDelayMs\":15", ReadLog());
    }

    [Fact]
    public async Task 바로_실행_키가_없는_슬롯도_실행한다()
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
        _hotkeys.OnMessage(Set1);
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
    public async Task 누르고_있는_동안의_반복_신호와_바로_실행_키_신호로는_다시_열지_않는다()
    {
        var press = Press();
        _hotkeys.OnMessage(Set1);
        _hotkeys.OnMessage(5);
        Assert.Equal((true, 1), (_view.IsOpen, _view.OpenCount));
        _now += QuickSlotService.ToggleLimit;
        await Release(press);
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
        _service.EmptyClicked += (_, number) => clicked.Add((number, _view.IsOpen));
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
        _hotkeys.OnMessage(Set1);
        Tick();
        Assert.False(_view.IsOpen);
        _hotkeys.OnMessage(Set1);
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
    [InlineData("directKey")]
    [InlineData("inactive")]
    public async Task 원_바깥을_누르거나_바로_실행_키를_누르거나_CSP가_활성에서_벗어나면_실행하지_않고_닫는다(string reason)
    {
        var press = Stay();
        _cursor = (900, 500);
        Tick();
        Assert.Equal((true, null), (_view.IsOpen, _view.Highlighted));

        _isMouseDown = reason == "outside";
        _isCspActive = reason != "inactive";
        if (reason == "directKey")
        {
            _hotkeys.OnMessage(5);
        }

        Tick();
        await press;

        Assert.Empty(_sent);
        Assert.False(_view.IsOpen);
        Assert.Contains($"\"state\":\"close\",\"reason\":\"{reason}\"", ReadLog());
    }

    [Fact]
    public async Task 세트_키는_편집하는_세트와_상관없이_언제나_그_세트의_원을_연다()
    {
        var saves = 0;
        _presets.Changed += (_, _) => saves++;
        var press = Press(F7);
        Assert.Equal(("세트 2", "Ctrl+F21"), (_view.SetName, _view.Targets[0].Label));
        MoveTo(500, 350);
        await Release(press, F7);
        Assert.Equal([("Ctrl+F21", "quickSlot1")], _sent);

        _cursor = (500, 500);
        _presets.Apply("세트 3");
        press = Press(F7);
        Assert.Equal("세트 2", _view.SetName);
        _now += QuickSlotService.ToggleLimit;
        await Release(press, F7);

        Assert.Equal(("세트 3", 0), (_presets.CurrentName, saves));
    }

    [Fact]
    public void 세트_키가_없는_세트는_등록하지_않아_열_수_없다()
    {
        Assert.Equal([5, Set1, Set2], _hotkeys.Registered);

        _ = _service.ReceiveAsync(QuickSlotService.IdOf(_presets.Presets[2]));

        Assert.False(_view.IsOpen);
    }

    [Fact]
    public async Task 세트_키를_누르고_있는_동안_다른_세트_키는_무시하고_로그에_남긴다()
    {
        var press = Press();
        _down.Add(F7);
        _hotkeys.OnMessage(Set2);
        Tick();
        Assert.Equal(("세트 1", 1), (_view.SetName, _view.OpenCount));

        MoveTo(500, 350);
        await Release(press);

        Assert.Equal([("Ctrl+F13", "quickSlot1")], _sent);
        Assert.Contains("다른 세트 키를 누르고 있음", ReadLog());
    }

    [Fact]
    public async Task 열어_둔_원에서_다른_세트_키를_누르면_그_자리에서_그_세트로_바뀌고_그_키를_떼도_남는다()
    {
        var press = Stay();
        _cursor = (520, 510);
        _down.Add(F7);
        _hotkeys.OnMessage(Set2);
        Tick();
        _down.Remove(F7);
        Tick();

        Assert.Equal((true, 1, "세트 2"), (_view.IsOpen, _view.OpenCount, _view.SetName));
        Assert.Equal(["Ctrl+F21", "", ""], _view.Targets.Take(3).Select(target => target.Label));
        Assert.Equal((500, 500), _view.OpenedAt);
        Assert.Equal("세트 1", _presets.CurrentName);
        Assert.Empty(_sent);

        Click(1, 1, 100);
        await press;
        Assert.Equal([("Ctrl+F21", "quickSlot1")], _sent);
        Assert.Contains("\"state\":\"switch\",\"preset\":\"세트 2\"", ReadLog());
    }

    [Fact]
    public async Task 바꾼_뒤에는_바꾼_세트의_키로_닫히고_앞_세트의_키로_되돌아간다()
    {
        var press = Stay();
        _hotkeys.OnMessage(Set2);
        _hotkeys.OnMessage(Set1);
        Assert.Equal(("세트 1", "Ctrl+F13"), (_view.SetName, _view.Targets[0].Label));
        _hotkeys.OnMessage(Set2);

        _down.Add(F7);
        _hotkeys.OnMessage(Set2);
        Tick();
        Assert.False(_view.IsOpen);
        _hotkeys.OnMessage(Set2);
        Tick();
        Assert.Equal((false, 1), (_view.IsOpen, _view.OpenCount));
        await Release(press, F7);
        Assert.Empty(_sent);
    }

    [Fact]
    public async Task 세트를_바꾼_키를_누른_채_실행하면_그_키를_뗄_때까지_다시_열지_않는다()
    {
        var press = Stay();
        _down.Add(F7);
        _hotkeys.OnMessage(Set2);
        Click(1, 1, 100);
        Assert.Equal([("Ctrl+F21", "quickSlot1")], _sent);

        // 앱이 키를 보낸 뒤의 반복 신호
        _hotkeys.OnMessage(Set2);
        Tick();
        Assert.Equal((false, 1), (_view.IsOpen, _view.OpenCount));

        await Release(press, F7);
        _ = Press(F7);
        Assert.Equal(2, _view.OpenCount);
    }

    [Fact]
    public async Task 누른_조각은_세트를_바꾸면_새_세트의_조각으로_실행하지_않는다()
    {
        var press = Stay();
        _cursor = At(1);
        _view.Press(1);
        _hotkeys.OnMessage(Set2);
        _view.Release();
        Tick();
        Tick();

        Assert.Equal((true, "세트 2"), (_view.IsOpen, _view.SetName));
        Assert.Empty(_sent);
        _hotkeys.OnMessage(Set2);
        Tick();
        await press;
    }

    [Fact]
    public void 열어_둔_원에서_연_세트를_지우거나_연결을_바꿔도_원은_그대로이고_다른_세트로는_바꿀_수_있다()
    {
        _ = Stay();
        _slots.ApplyLinks([new SlotSettings { No = 1, Link = Link("Ctrl+F20") }]);
        _presets.Delete();
        Assert.Equal("Ctrl+F13", _view.Targets[0].Label);
        Drag(1, At(5));
        Drop();
        Assert.Equal("Ctrl+F21", _presets.Saved[0].Slots.Single(slot => slot.No == 1).Link?.Keys);

        _hotkeys.OnMessage(Set2);
        Assert.Equal(("세트 2", "Ctrl+F21"), (_view.SetName, _view.Targets[0].Label));
    }

    [Fact]
    public async Task 편집하지_않는_세트의_원에서_순서를_바꾸면_그_세트에만_저장한다()
    {
        var saves = 0;
        _presets.Changed += (_, _) => saves++;
        var press = Press(F7);
        _ = Release(press, F7);

        Drag(1, At(3));
        Drop();

        Assert.Equal((true, 1, "", "Ctrl+F21"), (_view.IsOpen, saves, _view.Targets[0].Label, _view.Targets[2].Label));
        Assert.Equal((null, "Ctrl+F21"), (_presets.Saved[1].Slots[0].Link, _presets.Saved[1].Slots[2].Link?.Keys));
        AssertNotSwapped();
        _hotkeys.OnMessage(Set2);
        Tick();
        await press;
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
        Assert.Equal((F5, "Ctrl+F14"), (_slots.DirectKeys[4].Key.VirtualKey, _slots.DirectKeys[4].Label));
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
        Assert.Contains("\"kind\":\"link\",\"data\":{\"row\":\"slot\"", ReadLog());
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
    [InlineData("directKey")]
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
                _hotkeys.OnMessage(reason == "again" ? Set1 : 5);
                break;
        }

        Tick();
        await press;
        Assert.Equal((false, null), (_view.IsOpen, _view.Dragged));
        Drop();
        AssertNotSwapped();
    }

    [Fact]
    public void 떼기_전에_누름이_끊기면_취소하고_끄는_동안에는_세트를_바꾸지_않는다()
    {
        _ = Stay();
        Drag(1, At(5));
        _hotkeys.OnMessage(Set2);
        Assert.Equal("세트 1", _view.SetName);

        _view.LosePress();
        Assert.Null(_view.Dragged);
        Drop();
        AssertNotSwapped();

        _hotkeys.OnMessage(Set2);
        Assert.Equal("세트 2", _view.SetName);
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

        _hotkeys.OnMessage(Set1);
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

        Assert.Contains("첫 설정 도움", _view.ColorProblem);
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
            _hotkeys.OnMessage(Set1);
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
        _hotkeys.OnMessage(Set1);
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
    public void 세트_키를_바꾸거나_지우거나_세트를_지우면_등록도_바뀌고_등록하지_못하면_그_세트에만_알린다()
    {
        var (first, second) = (_presets.Presets[0], _presets.Presets[1]);
        first.Clear();
        Assert.Equal([5, Set2], _hotkeys.Registered);

        _takenKey = F8;
        first.StartCapture();
        first.Press(F8, hasModifier: false);
        Assert.Equal(("다른 프로그램이 이 키를 쓰고 있습니다", ""), (first.ProblemText, second.ProblemText));
        Assert.All(_slots.DirectKeys, row => Assert.False(row.Key.IsKeyTaken));

        _presets.Apply("세트 2");
        _presets.Delete();
        Assert.Equal([5], _hotkeys.Registered);
        _presets.Add();
        var added = _presets.Presets[^1];
        added.StartCapture();
        added.Press(F7, hasModifier: false);
        Assert.Equal([5, QuickSlotService.IdOf(added)], _hotkeys.Registered);
        Assert.NotEqual(Set2, QuickSlotService.IdOf(added));
    }

    /// <summary>
    /// 세트 키를 누른다. xUnit은 기다린 뒤의 일을 다른 스레드로 넘기지만, 앱에서는 모두 화면 스레드에서 차례로 돈다.
    /// 여기서도 <see cref="Tick"/> 안에서 바로 이어지게 해, PC가 바쁠 때 순서가 달라지지 않게 한다.
    /// </summary>
    private Task Press(int key = F6)
    {
        SynchronizationContext.SetSynchronizationContext(null);
        _down.Add(key);
        return _service.ReceiveAsync(key == F6 ? Set1 : Set2);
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
        TimeSpan.FromSeconds(30)));

    private Task Release(Task press, int key = F6)
    {
        _down.Remove(key);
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

        public event Action<(int X, int Y)>? ColorPicked;

        public bool IsColorReady { get; private set; } = true;

        public string ColorProblem { get; private set; } = "";

        public int? Dragged { get; private set; }

        public (int X, int Y) DragMoved { get; private set; }

        public string SetName { get; private set; } = "";

        public Exception? Error { get; set; }

        public bool IsOpen { get; private set; }

        public int OpenCount { get; private set; }

        public (int X, int Y) OpenedAt { get; private set; }

        public int? Highlighted { get; private set; }

        public IReadOnlyList<QuickSlotTarget> Targets { get; private set; } = [];

        public QuickSlotCircle Open(IReadOnlyList<QuickSlotTarget> targets, string setName, (int X, int Y) cursor)
        {
            if (Error is not null)
            {
                throw Error;
            }

            (IsOpen, OpenedAt, Highlighted) = (true, cursor, null);
            Show(targets, setName);
            OpenCount++;
            // 실제 창처럼 열 때마다 다른 원이다
            return Circle with { };
        }

        public void Show(IReadOnlyList<QuickSlotTarget> targets, string setName) => (Targets, SetName) = (targets, setName);

        public void ShowDrag(int? number, (int X, int Y) moved) => (Dragged, DragMoved) = (number, moved);

        public void Highlight(int? number) => Highlighted = number;

        public void SetColorReady(bool isReady) => IsColorReady = isReady;

        public void ShowColorProblem(string text) => ColorProblem = text;

        public void PressColor() => ColorPressed?.Invoke();

        public void PickColor(int x, int y) => ColorPicked?.Invoke((x, y));

        public void Hide() => IsOpen = false;

        public void Press(int? number) => Pressed?.Invoke(number);

        public void Release() => Released?.Invoke();

        public void LosePress() => PressLost?.Invoke();
    }
}

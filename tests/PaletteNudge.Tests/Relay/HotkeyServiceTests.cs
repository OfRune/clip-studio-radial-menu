using PaletteNudge.Relay;

namespace PaletteNudge.Tests.Relay;

public class HotkeyServiceTests
{
    private const int F5 = 0x74;
    private const int F6 = 0x75;

    private readonly List<string> _calls = [];
    private readonly List<int> _pressed = [];
    private readonly HotkeyService _hotkeys;
    private int? _takenKey;

    public HotkeyServiceTests()
    {
        _hotkeys = new HotkeyService(
            (id, key) =>
            {
                _calls.Add($"+{id}:{key:X}");
                return key == _takenKey ? 1409 : null;
            },
            id => _calls.Add($"-{id}"));
        _hotkeys.Pressed += _pressed.Add;
    }

    [Fact]
    public void CSP가_활성인_동안만_등록한다()
    {
        _hotkeys.SetKey(1, F5);
        _hotkeys.SetKey(3, F6);
        Assert.Empty(_calls);

        _hotkeys.SetActive(true);
        _hotkeys.SetActive(true);
        Assert.Equal(["+1:74", "+3:75"], _calls);

        _hotkeys.SetActive(false);
        Assert.Equal(["+1:74", "+3:75", "-1", "-3"], _calls);
        Assert.Empty(_hotkeys.Registered);
    }

    [Fact]
    public void 등록되어_있을_때_온_메시지만_알린다()
    {
        _hotkeys.SetKey(1, F5);
        _hotkeys.OnMessage(1);
        _hotkeys.SetActive(true);
        _hotkeys.OnMessage(1);
        _hotkeys.OnMessage(2);
        _hotkeys.SetActive(false);
        _hotkeys.OnMessage(1);

        Assert.Equal([1], _pressed);
    }

    [Fact]
    public void 활성인_동안_키를_바꾸거나_지우면_바로_반영한다()
    {
        _hotkeys.SetKey(1, F5);
        _hotkeys.SetActive(true);

        _hotkeys.SetKey(1, F5);
        _hotkeys.SetKey(1, F6);
        _hotkeys.SetKey(1, null);

        Assert.Equal(["+1:74", "-1", "+1:75", "-1"], _calls);
    }

    [Fact]
    public void 다른_프로그램이_쓰는_키는_오류를_알리고_등록을_풀지_않는다()
    {
        var tried = new List<(int, int?)>();
        _hotkeys.RegistrationTried += (id, code) => tried.Add((id, code));
        _takenKey = F5;
        _hotkeys.SetKey(1, F5);
        _hotkeys.SetKey(2, F6);

        _hotkeys.SetActive(true);
        _hotkeys.SetActive(false);

        Assert.Equal([(1, 1409), (2, null)], tried);
        Assert.DoesNotContain("-1", _calls);
    }
}

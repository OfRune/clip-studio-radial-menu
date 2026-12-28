using PaletteNudge.Logging;
using PaletteNudge.Relay;
using PaletteNudge.Settings;
using PaletteNudge.Slots;
using PaletteNudge.Tools;

namespace PaletteNudge.Tests.Slots;

/// <summary>슬롯 줄의 시험 전송(FR-016, FR-043).</summary>
public class SlotTesterTests
{
    private const int F13 = 49;

    private readonly List<KeySequence> _sent = [];
    private TimeSpan _now;
    private bool _isActive;
    private bool _isRunning = true;
    private int _broughtForward;
    private Func<SendResult> _result = () => SendResult.Sent;
    private Action _onDelay = () => { };

    [Fact]
    public async Task CSP를_앞으로_가져오려고_시도하고_활성이_되면_그_슬롯의_연결을_한_번_보낸다()
    {
        var list = Create();
        var slot = list.DirectKeys[0];
        _isActive = true;

        await list.TestAsync(slot);

        Assert.Equal(1, _broughtForward);
        Assert.Equal("F13", Assert.Single(_sent).KeysText);
        Assert.Equal("보냈습니다. CSP에서 도구가 바뀌었는지 직접 확인하세요", slot.TestText);
        Assert.True(slot.CanTest);
    }

    [Fact]
    public async Task 기다리는_동안_남은_시간을_보이고_다른_슬롯은_누를_수_없고_같은_버튼으로_취소한다()
    {
        var list = Create(Linked(2));
        var (first, second) = (list.DirectKeys[0], list.DirectKeys[1]);
        var waiting = new List<string>();
        var states = new List<(bool, bool, bool, string)>();
        first.PropertyChanged += (_, _) =>
        {
            if (first.TestText.StartsWith("CSP 창을", StringComparison.Ordinal))
            {
                waiting.Add(first.TestText);
                states.Add((first.IsTesting, second.CanTest, first.CanTest, first.TestButtonText));
            }
        };
        Task? ignored = null;
        Task? cancel = null;
        _onDelay = () =>
        {
            if (_now >= TimeSpan.FromSeconds(2) && cancel is null)
            {
                // 다른 슬롯을 눌러도 무시하고, 같은 슬롯을 다시 누르면 취소한다
                ignored = list.TestAsync(second);
                cancel = list.TestAsync(first);
            }
        };

        await list.TestAsync(first);
        await ignored!;
        await cancel!;

        Assert.Equal("CSP 창을 눌러 주세요 (남은 시간 30초)", waiting[0]);
        Assert.Equal((true, false, true, "취소"), states[0]);
        Assert.Equal("취소되었습니다", first.TestText);
        Assert.Equal(("", true, false), (second.TestText, second.CanTest, first.IsTesting));
        Assert.Empty(_sent);
    }

    [Fact]
    public async Task 시간이_지나면_보내지_않고_취소되었다고_알린다()
    {
        var list = Create();

        await list.TestAsync(list.DirectKeys[0]);

        Assert.StartsWith("취소되었습니다. 30초 안에", list.DirectKeys[0].TestText, StringComparison.Ordinal);
        Assert.Empty(_sent);
    }

    [Fact]
    public async Task 연결이_비었거나_쓸_수_없거나_CSP가_없으면_보내지_않고_이유를_보인다()
    {
        var list = Create(Linked(2, "없음"));
        _isActive = true;

        await list.TestAsync(list.DirectKeys[2]);
        await list.TestAsync(list.DirectKeys[1]);
        _isRunning = false;
        await list.TestAsync(list.DirectKeys[0]);

        Assert.Equal("연결이 비어 있습니다. 먼저 연결하세요", list.DirectKeys[2].TestText);
        Assert.Equal("연결을 지금 쓸 수 없어서 보내지 않았습니다", list.DirectKeys[1].TestText);
        Assert.Equal("CSP가 실행 중이 아닙니다. CSP를 먼저 실행하세요", list.DirectKeys[0].TestText);
        Assert.Empty(_sent);
        Assert.Equal(0, _broughtForward);
    }

    [Theory]
    [InlineData((int)SendResult.NotActive, "보내는 중에 CSP가 활성 창이 아니게 되어 멈췄습니다")]
    [InlineData((int)SendResult.Busy, "앞의 키를 보내는 중이라 보내지 않았습니다")]
    [InlineData((int)SendResult.Rejected, "Windows가 키를 받아들이지 않았습니다")]
    public async Task 보내지_못한_이유를_그_줄에_보인다(int result, string text)
    {
        var list = Create();
        _isActive = true;
        _result = () => (SendResult)result;

        await list.TestAsync(list.DirectKeys[0]);

        Assert.Equal(text, list.DirectKeys[0].TestText);
    }

    private static SlotSettings Linked(int number, string uuid = "G") =>
        new() { No = number, Link = new SlotLinkSettings { SubtoolUuid = uuid, SubtoolName = "G펜" } };

    /// <summary>슬롯 1은 G펜(기준 키 F13)에 연결되어 있다.</summary>
    private SlotListViewModel Create(params SlotSettings[] more)
    {
        var list = new SlotListViewModel([Linked(1), .. more], NullLog.Instance);
        list.UseTools(new KeySequenceBuilder(
            ToolReadResult.Empty with
            {
                Tools = [new Tool("T", "펜", [new SubToolGroup("S", "펜", [new SubTool("G", "G펜", F13)])])],
                UsedKeys = [F13],
            },
            null));
        var sender = new TestSender(
            () => _isActive,
            keys =>
            {
                _sent.Add(keys);
                return Task.FromResult(_result());
            },
            () => _now,
            time =>
            {
                _now += time;
                _onDelay();
                return Task.CompletedTask;
            });
        list.UseTester(new SlotTester(sender, () => _isRunning, () => _broughtForward++));
        return list;
    }
}

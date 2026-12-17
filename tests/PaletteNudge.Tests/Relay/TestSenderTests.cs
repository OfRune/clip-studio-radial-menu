using PaletteNudge.Relay;

namespace PaletteNudge.Tests.Relay;

public class TestSenderTests
{
    private static readonly ushort[] Keys = [0x31, 0xBC];

    private readonly List<(TimeSpan At, IReadOnlyList<ushort> Keys)> _sent = [];
    private TimeSpan _now;

    [Fact]
    public async Task CSP가_활성이_되고_1초_뒤에_한_번만_보낸다()
    {
        var sender = Create(isActive: () => _now >= TimeSpan.FromSeconds(3));

        var result = await sender.SendAsync(Keys, _ => { });

        Assert.Equal(SendResult.Sent, result);
        var sent = Assert.Single(_sent);
        Assert.Equal(Keys, sent.Keys);
        Assert.InRange(sent.At, TimeSpan.FromSeconds(4), TimeSpan.FromSeconds(4.2));
    }

    [Fact]
    public async Task 기다리는_중에_다른_창으로_바뀌면_처음부터_다시_기다린다()
    {
        // 0~0.5초 활성, 0.5~2초 다른 창, 2초부터 활성
        var sender = Create(isActive: () => _now < TimeSpan.FromSeconds(0.5) || _now >= TimeSpan.FromSeconds(2));

        await sender.SendAsync(Keys, _ => { });

        Assert.InRange(Assert.Single(_sent).At, TimeSpan.FromSeconds(3), TimeSpan.FromSeconds(3.2));
    }

    [Fact]
    public async Task CSP가_활성이_되지_않으면_30초_뒤_보내지_않고_끝낸다()
    {
        var left = new List<TimeSpan>();

        var result = await Create(isActive: () => false).SendAsync(Keys, left.Add);

        Assert.Equal(SendResult.TimedOut, result);
        Assert.Empty(_sent);
        Assert.Equal(TestSender.Timeout, _now);
        Assert.Equal(TestSender.Timeout, left[0]);
    }

    [Fact]
    public async Task Windows가_받아들이지_않으면_다시_보내지_않고_알린다()
    {
        var result = await Create(isActive: () => true, accepted: false).SendAsync(Keys, _ => { });

        Assert.Equal(SendResult.Rejected, result);
        Assert.Single(_sent);
    }

    [Fact]
    public async Task 화면은_보내는_동안_버튼을_막고_끝나면_결과를_알린다()
    {
        var sendable = new List<bool>();
        var viewModel = new SendTestViewModel(Create(isActive: () => true));
        viewModel.PropertyChanged += (_, _) => sendable.Add(viewModel.CanSend);

        await viewModel.SendAsync();

        Assert.False(sendable[0]);
        Assert.True(viewModel.CanSend);
        Assert.StartsWith("보냈습니다", viewModel.StatusText);
        Assert.Equal(KeySequence.Samples[0].VirtualKeys, Assert.Single(_sent).Keys);
    }

    private TestSender Create(Func<bool> isActive, bool accepted = true) => new(
        isActive,
        keys =>
        {
            _sent.Add((_now, keys));
            return accepted;
        },
        () => _now,
        time =>
        {
            _now += time;
            return Task.CompletedTask;
        });
}

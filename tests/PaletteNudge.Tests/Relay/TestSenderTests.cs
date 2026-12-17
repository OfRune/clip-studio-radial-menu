using System.IO;
using PaletteNudge.Logging;
using PaletteNudge.Relay;

namespace PaletteNudge.Tests.Relay;

public sealed class TestSenderTests : IDisposable
{
    private static readonly KeySequence Keys = new("리얼 G 펜", [0x7C, KeySequence.Period, KeySequence.Period]);

    private readonly string _root = Directory.CreateTempSubdirectory("paletteNudge-test-").FullName;
    private readonly LogService _log;
    private readonly List<(TimeSpan At, KeySequence Keys)> _sent = [];
    private TimeSpan _now;

    public TestSenderTests() => _log = new LogService(_root);

    public void Dispose()
    {
        _log.Dispose();
        Directory.Delete(_root, recursive: true);
    }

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
    public async Task 보내지_못하면_다시_보내지_않고_이유를_돌려준다()
    {
        var result = await Create(isActive: () => true, SendResult.Rejected).SendAsync(Keys, _ => { });

        Assert.Equal(SendResult.Rejected, result);
        Assert.Single(_sent);
    }

    [Fact]
    public async Task 화면은_보내는_동안_버튼을_막고_끝나면_결과를_알린다()
    {
        var sendable = new List<bool>();
        var viewModel = CreateView(isActive: () => true);
        await viewModel.SendAsync();
        Assert.Empty(_sent);
        Assert.False(viewModel.CanSend);

        viewModel.Select(Keys);
        Assert.Equal("보낼 키: F13 . .  →  리얼 G 펜", viewModel.SelectedText);
        viewModel.PropertyChanged += (_, _) => sendable.Add(viewModel.CanSend);
        await viewModel.SendAsync();

        Assert.False(sendable[0]);
        Assert.True(viewModel.CanSend);
        Assert.StartsWith("보냈습니다", viewModel.StatusText);
        Assert.Equal(Keys, Assert.Single(_sent).Keys);
    }

    [Fact]
    public async Task 시간이_지나_보내지_않으면_로그에_남긴다()
    {
        var viewModel = CreateView(isActive: () => false);
        viewModel.Select(Keys);
        await viewModel.SendAsync();

        _log.Dispose();
        Assert.Contains("\"kind\":\"skip\"", File.ReadAllText(Assert.Single(Directory.GetFiles(_root))));
    }

    [Fact]
    public void 간격을_바꾸면_전송에_반영하고_저장하도록_알린다()
    {
        var relay = CreateRelay();
        relay.GapMs = 7;
        var viewModel = new SendTestViewModel(Create(isActive: () => true), relay, _log);
        var changed = 0;
        viewModel.GapChanged += (_, _) => changed++;
        Assert.Equal([0, 5, 7, 10, 20, 30, 50, 100], viewModel.Gaps);

        viewModel.GapMs = 20;
        viewModel.GapMs = 20;

        Assert.Equal((20, 1), (relay.GapMs, changed));
    }

    private SendTestViewModel CreateView(Func<bool> isActive) => new(Create(isActive), CreateRelay(), _log);

    private RelayService CreateRelay() => new(() => false, _ => null, _ => Task.CompletedTask, _log);

    private TestSender Create(Func<bool> isActive, SendResult result = SendResult.Sent) => new(
        isActive,
        keys =>
        {
            _sent.Add((_now, keys));
            return Task.FromResult(result);
        },
        () => _now,
        time =>
        {
            _now += time;
            return Task.CompletedTask;
        });
}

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
        var viewModel = new SendTestViewModel(Create(isActive: () => true), _log);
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
        var viewModel = new SendTestViewModel(Create(isActive: () => false), _log);
        viewModel.Select(Keys);
        await viewModel.SendAsync();

        _log.Dispose();
        Assert.Contains("\"kind\":\"skip\"", File.ReadAllText(Assert.Single(Directory.GetFiles(_root))));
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

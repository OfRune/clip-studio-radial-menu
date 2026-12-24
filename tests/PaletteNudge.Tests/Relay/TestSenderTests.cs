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
        Assert.True(_log.Close(TimeSpan.FromSeconds(30)));
        Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public async Task CSP가_활성이_되고_1초_뒤에_한_번만_보낸다()
    {
        var sender = Create(isActive: () => _now >= TimeSpan.FromSeconds(3));

        var result = await SendAsync(sender);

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

        await SendAsync(sender);

        Assert.InRange(Assert.Single(_sent).At, TimeSpan.FromSeconds(3), TimeSpan.FromSeconds(3.2));
    }

    [Fact]
    public async Task CSP가_활성이_되지_않으면_30초_뒤_보내지_않고_끝낸다()
    {
        var left = new List<TimeSpan>();

        var result = await Create(isActive: () => false).SendAsync(Keys, left.Add, default);

        Assert.Equal(SendResult.TimedOut, result);
        Assert.Empty(_sent);
        Assert.Equal(TestSender.Timeout, _now);
        Assert.Equal(TestSender.Timeout, left[0]);
    }

    [Fact]
    public async Task 보내지_못하면_다시_보내지_않고_이유를_돌려준다()
    {
        var result = await SendAsync(Create(isActive: () => true, () => SendResult.Rejected));

        Assert.Equal(SendResult.Rejected, result);
        Assert.Single(_sent);
    }

    [Fact]
    public async Task 기다리는_중에_취소하면_보내지_않는다()
    {
        using var cancel = new CancellationTokenSource();
        var sender = Create(isActive: () => true);

        Assert.Equal(SendResult.Canceled, await sender.SendAsync(Keys, _ => cancel.Cancel(), cancel.Token));
        Assert.Empty(_sent);
    }

    private static Task<SendResult> SendAsync(TestSender sender) => sender.SendAsync(Keys, _ => { }, default);

    private TestSender Create(Func<bool> isActive, Func<SendResult>? result = null) => new(
        isActive,
        keys =>
        {
            _sent.Add((_now, keys));
            return Task.FromResult(result?.Invoke() ?? SendResult.Sent);
        },
        () => _now,
        time =>
        {
            _now += time;
            return Task.CompletedTask;
        });
}

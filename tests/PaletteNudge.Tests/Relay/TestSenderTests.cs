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

        var result = await Create(isActive: () => false).SendAsync(Keys, 1, left.Add, _ => { }, default);

        Assert.Equal(SendResult.TimedOut, result);
        Assert.Empty(_sent);
        Assert.Equal(TestSender.Timeout, _now);
        Assert.Equal(TestSender.Timeout, left[0]);
    }

    [Fact]
    public async Task 보내지_못하면_다시_보내지_않고_이유를_돌려준다()
    {
        var result = await SendAsync(Create(isActive: () => true, () => SendResult.Rejected), count: 3);

        Assert.Equal(SendResult.Rejected, result);
        Assert.Single(_sent);
    }

    [Fact]
    public async Task 앞의_전송이_끝나고_500ms_뒤에_정한_횟수만큼_반복한다()
    {
        var counts = new List<int>();

        var result = await Create(isActive: () => true).SendAsync(Keys, 3, _ => { }, counts.Add, default);

        Assert.Equal(SendResult.Sent, result);
        Assert.Equal([1, 2, 3], counts);
        var start = _sent[0].At;
        Assert.Equal([0, 500, 1000], _sent.Select(sent => (sent.At - start).TotalMilliseconds));
    }

    [Fact]
    public async Task 반복하다가_보내지_못하면_거기서_멈춘다()
    {
        var sender = Create(isActive: () => true, () => _sent.Count < 3 ? SendResult.Sent : SendResult.NotActive);

        Assert.Equal(SendResult.NotActive, await SendAsync(sender, count: 10));
        Assert.Equal(3, _sent.Count);
    }

    [Fact]
    public async Task 반복하는_사이에_다른_창으로_바뀌면_그_창에_보내지_않는다()
    {
        var keysSent = 0;
        var isActive = true;
        var relay = new RelayService(
            () => isActive,
            _ =>
            {
                keysSent++;
                return null;
            },
            _ => Task.CompletedTask,
            _log);
        var sender = new TestSender(
            () => isActive,
            keys => relay.SendAsync(keys, TestSender.Source),
            () => _now,
            time =>
            {
                _now += time;
                isActive = time != TestSender.RepeatInterval;
                return Task.CompletedTask;
            });

        Assert.Equal(SendResult.NotActive, await SendAsync(sender, count: 10));
        Assert.Equal(1, keysSent);
    }

    [Fact]
    public async Task 기다리는_중에_취소하면_보내지_않는다()
    {
        using var cancel = new CancellationTokenSource();
        var sender = Create(isActive: () => true);

        Assert.Equal(SendResult.Canceled, await sender.SendAsync(Keys, 1, _ => cancel.Cancel(), _ => { }, cancel.Token));
        Assert.Empty(_sent);
    }

    [Fact]
    public async Task 화면에서_반복을_취소하면_멈추고_보낸_횟수를_알린다()
    {
        var viewModel = CreateView(isActive: () => true);
        viewModel.Select(Keys);
        viewModel.RepeatText = "100";
        Assert.False(viewModel.CanCancel);
        var couldCancel = false;
        viewModel.PropertyChanged += (_, _) =>
        {
            if (_sent.Count == 2 && viewModel.CanCancel)
            {
                couldCancel = true;
                viewModel.Cancel();
            }
        };

        await viewModel.SendAsync();

        Assert.True(couldCancel);
        Assert.Equal(2, _sent.Count);
        Assert.Equal("취소했습니다. 그 전에 2번 보냈습니다", viewModel.StatusText);
        Assert.Equal((true, false), (viewModel.CanSend, viewModel.CanCancel));
        Assert.True(_log.Close(TimeSpan.FromSeconds(30)));
        Assert.Contains("사용자가 취소함", File.ReadAllText(Assert.Single(Directory.GetFiles(_root))));
    }

    [Fact]
    public async Task 고른_서브툴이_없거나_CSP가_꺼져_있으면_보내지_않고_안내한다()
    {
        var viewModel = CreateView(isActive: () => true, isRunning: false);
        await viewModel.SendAsync();
        Assert.Contains("서브툴을 먼저 고르세요", viewModel.StatusText);

        viewModel.Select(Keys);
        await viewModel.SendAsync();

        Assert.Contains("CSP를 먼저 실행", viewModel.StatusText);
        Assert.True(viewModel.CanSend);
        Assert.Empty(_sent);
    }

    [Theory]
    [InlineData("")]
    [InlineData("0")]
    [InlineData("101")]
    [InlineData("열")]
    public async Task 반복_횟수가_1에서_100이_아니면_보내지_않고_안내한다(string repeat)
    {
        var viewModel = CreateView(isActive: () => true);
        viewModel.Select(Keys);
        viewModel.RepeatText = repeat;

        await viewModel.SendAsync();

        Assert.Contains("1~100", viewModel.StatusText);
        Assert.Empty(_sent);
    }

    [Fact]
    public async Task 화면은_보내는_동안_버튼을_막고_끝나면_결과를_알린다()
    {
        var sendable = new List<bool>();
        var viewModel = CreateView(isActive: () => true);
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

        Assert.True(_log.Close(TimeSpan.FromSeconds(30)));
        Assert.Contains("\"kind\":\"skip\"", File.ReadAllText(Assert.Single(Directory.GetFiles(_root))));
    }

    [Fact]
    public void 간격을_바꾸면_전송에_반영하고_저장하도록_알린다()
    {
        var relay = CreateRelay();
        relay.GapMs = 7;
        var viewModel = new SendTestViewModel(Create(isActive: () => true), relay, () => true, _log);
        var changed = 0;
        viewModel.GapChanged += (_, _) => changed++;
        Assert.Equal([0, 5, 7, 10, 20, 30, 50, 100], viewModel.Gaps);

        viewModel.GapMs = 20;
        viewModel.GapMs = 20;

        Assert.Equal((20, 1), (relay.GapMs, changed));
    }

    private SendTestViewModel CreateView(Func<bool> isActive, bool isRunning = true) =>
        new(Create(isActive), CreateRelay(), () => isRunning, _log);

    private static Task<SendResult> SendAsync(TestSender sender, int count = 1) =>
        sender.SendAsync(Keys, count, _ => { }, _ => { }, default);

    private RelayService CreateRelay() => new(() => false, _ => null, _ => Task.CompletedTask, _log);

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

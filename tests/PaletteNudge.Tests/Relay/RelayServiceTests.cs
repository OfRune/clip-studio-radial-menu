using System.IO;
using PaletteNudge.Logging;
using PaletteNudge.Relay;

namespace PaletteNudge.Tests.Relay;

public sealed class RelayServiceTests : IDisposable
{
    private const ushort F13 = 0x7C;

    private static readonly KeySequence Keys = new("둥근 펜", [F13, KeySequence.Period, KeySequence.Period]) { LinkType = "subTool", TargetUuid = "R" };

    private static readonly KeySequence Macro = new("모두 선택 후 복사", ['A', 'C'])
    {
        Steps =
        [
            new KeySequence("Ctrl+A", ['A']) { Modifiers = [KeySequence.Ctrl] },
            new KeySequence("Ctrl+Shift+C", ['C']) { Modifiers = [KeySequence.Ctrl, KeySequence.Shift] },
        ],
        LinkType = "feature",
    };

    private readonly string _root = Directory.CreateTempSubdirectory("paletteNudge-test-").FullName;
    private readonly LogService _log;
    private readonly RelayService _relay;
    private readonly List<ushort[]> _sent = [];
    private readonly List<KeySequence> _parts = [];
    private readonly List<double> _delays = [];
    private Func<bool> _isActive = () => true;
    private Func<int?> _errorCode = () => null;
    private Func<Task> _onDelay = () => Task.CompletedTask;

    public RelayServiceTests()
    {
        _log = new LogService(_root);
        _relay = new RelayService(
            () => _isActive(),
            keys =>
            {
                _sent.Add([.. keys.Modifiers, .. keys.VirtualKeys]);
                _parts.Add(keys);
                return _errorCode();
            },
            time =>
            {
                _delays.Add(time.TotalMilliseconds);
                return _onDelay();
            },
            _log);
    }

    public void Dispose()
    {
        Assert.True(_log.Close(TimeSpan.FromSeconds(30)));
        Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public async Task 간격이_0이면_기다리지_않고_한_번에_보낸다()
    {
        var sending = _relay.SendAsync(Keys, "test");

        Assert.True(sending.IsCompletedSuccessfully);
        Assert.Equal(SendResult.Sent, await sending);
        Assert.Equal(Keys.VirtualKeys, Assert.Single(_sent));
        Assert.Empty(_delays);
        var log = Assert.Single(ReadLog());
        Assert.Contains("\"kind\":\"relay\"", log);
        Assert.Contains("\"source\":\"test\",\"target\":\"둥근 펜\",\"type\":\"subTool\",\"uuid\":\"R\",\"shared\":null,\"keys\":[124,190,190],\"gapMs\":0,\"ms\":", log);
    }

    [Fact]
    public async Task 매크로는_간격이_0이면_모든_단계를_한_번에_보내고_로그에_단계마다_수정키와_키를_남긴다()
    {
        Assert.Equal(SendResult.Sent, await _relay.SendAsync(Macro, "slot1"));

        Assert.Same(Macro, Assert.Single(_parts));
        Assert.Empty(_delays);
        Assert.Contains("\"type\":\"feature\",\"uuid\":null,\"shared\":null,\"keys\":[17,65,17,16,67],\"gapMs\":0", Assert.Single(ReadLog()));
    }

    [Fact]
    public async Task 매크로는_간격이_있으면_단계마다_수정키와_함께_나눠_보낸다()
    {
        _relay.GapMs = 30;

        Assert.Equal(SendResult.Sent, await _relay.SendAsync(Macro, "slot1"));

        Assert.Equal([[KeySequence.Ctrl, 'A'], [KeySequence.Ctrl, KeySequence.Shift, 'C']], _sent);
        Assert.Equal([30], _delays);
    }

    [Fact]
    public async Task 매크로를_나눠_보내다_CSP가_비활성이_되면_남은_단계를_보내지_않는다()
    {
        _relay.GapMs = 30;
        _onDelay = () =>
        {
            _isActive = () => false;
            return Task.CompletedTask;
        };

        Assert.Equal(SendResult.NotActive, await _relay.SendAsync(Macro, "slot1"));

        Assert.Equal([[KeySequence.Ctrl, 'A']], _sent);
        Assert.Contains("\"unsentKeys\":1", Assert.Single(ReadLog()));
    }

    [Fact]
    public async Task 간격이_있으면_키마다_나눠_보내고_사이에만_기다린다()
    {
        _relay.GapMs = 20;

        Assert.Equal(SendResult.Sent, await _relay.SendAsync(Keys, "test"));

        Assert.Equal([[F13], [KeySequence.Period], [KeySequence.Period]], _sent);
        Assert.Equal([20, 20], _delays);
        Assert.Contains("\"gapMs\":20", Assert.Single(ReadLog()));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(20)]
    public async Task 수정키는_간격과_상관없이_키와_한_번에_보내고_로그에_남긴다(int gapMs)
    {
        _relay.GapMs = gapMs;

        await _relay.SendAsync(new KeySequence("Ctrl+F13", [F13]) { Modifiers = [KeySequence.Ctrl] }, "slot1");

        Assert.Equal([KeySequence.Ctrl, F13], Assert.Single(_sent));
        Assert.Contains("\"keys\":[17,124]", Assert.Single(ReadLog()));
    }

    [Fact]
    public async Task CSP가_활성_창이_아니면_보내지_않고_로그에_남긴다()
    {
        _isActive = () => false;

        Assert.Equal(SendResult.NotActive, await _relay.SendAsync(Keys, "test"));

        Assert.Empty(_sent);
        Assert.Contains("\"unsentKeys\":3", Assert.Single(ReadLog()));
    }

    [Fact]
    public async Task 나눠_보내는_중에_다른_창으로_바뀌면_남은_키를_보내지_않는다()
    {
        _relay.GapMs = 20;
        _onDelay = () =>
        {
            _isActive = () => false;
            return Task.CompletedTask;
        };

        Assert.Equal(SendResult.NotActive, await _relay.SendAsync(Keys, "test"));

        Assert.Equal([[F13]], _sent);
        Assert.Contains("\"unsentKeys\":2", Assert.Single(ReadLog()));
    }

    [Fact]
    public async Task 보내는_중에_들어온_요청은_버리고_끝나면_다시_받는다()
    {
        _relay.GapMs = 20;
        var gap = new TaskCompletionSource();
        _onDelay = () => gap.Task;
        var first = _relay.SendAsync(Keys, "test");

        Assert.Equal(SendResult.Busy, await _relay.SendAsync(Keys, "test"));
        Assert.Single(_sent);

        gap.SetResult();
        Assert.Equal(SendResult.Sent, await first);
        Assert.Equal(3, _sent.Count);
        Assert.Equal(SendResult.Sent, await _relay.SendAsync(Keys, "test"));
    }

    [Fact]
    public async Task Windows가_받아들이지_않으면_멈추고_다시_보내지_않는다()
    {
        _relay.GapMs = 20;
        _errorCode = () => 5;

        Assert.Equal(SendResult.Rejected, await _relay.SendAsync(Keys, "test"));

        Assert.Single(_sent);
        Assert.Contains("\"call\":\"SendInput\",\"code\":5", Assert.Single(ReadLog()));
    }

    [Fact]
    public async Task 오류가_나도_다음_요청을_받는다()
    {
        _isActive = () => throw new InvalidOperationException();
        await Assert.ThrowsAsync<InvalidOperationException>(() => _relay.SendAsync(Keys, "test"));

        _isActive = () => true;
        Assert.Equal(SendResult.Sent, await _relay.SendAsync(Keys, "test"));
    }

    [Theory]
    [InlineData(-1, 0)]
    [InlineData(5000, RelayService.MaxGapMs)]
    public void 범위를_벗어난_간격은_가까운_끝값으로_바꾼다(int value, int expected)
    {
        _relay.GapMs = value;

        Assert.Equal(expected, _relay.GapMs);
    }

    private string[] ReadLog()
    {
        Assert.True(_log.Close(TimeSpan.FromSeconds(30)));
        return File.ReadAllLines(Assert.Single(Directory.GetFiles(_root)));
    }
}

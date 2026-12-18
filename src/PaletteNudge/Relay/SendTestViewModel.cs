using System.ComponentModel;
using PaletteNudge.Logging;
using PaletteNudge.Strings;

namespace PaletteNudge.Relay;

/// <summary>키 전송 시험 영역의 상태.</summary>
internal sealed class SendTestViewModel(TestSender sender, RelayService relay, Func<bool> isCspRunning, ILog log)
    : INotifyPropertyChanged
{
    private static readonly int[] UsualGaps = [0, 5, 10, 20, 30, 50, 100];

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>사용자가 키 사이 간격을 바꿨다.</summary>
    public event EventHandler? GapChanged;

    private KeySequence? _selected;
    private CancellationTokenSource? _sending;

    public bool CanSend => _sending is null;

    public bool CanCancel => _sending is { IsCancellationRequested: false };

    public string SelectedText => _selected is { } keys
        ? Ui.Format("sendTest.selected", keys.KeysText, keys.Name)
        : Ui.Get("sendTest.pick");

    /// <summary>고를 수 있는 키 사이 간격(ms). 설정 파일에 적힌 다른 값도 보인다.</summary>
    public IReadOnlyList<int> Gaps { get; } = UsualGaps.Append(relay.GapMs).Distinct().Order().ToList();

    public int GapMs
    {
        get => relay.GapMs;
        set
        {
            if (value != relay.GapMs)
            {
                relay.GapMs = value;
                GapChanged?.Invoke(this, EventArgs.Empty);
            }
        }
    }

    /// <summary>사용자가 적은 반복 횟수. 보낼 때 확인한다.</summary>
    public string RepeatText { get; set; } = "1";

    public string StatusText { get; private set; } = "";

    /// <summary>보낼 키 순서를 바꾼다. 이미 기다리는 중인 전송은 바뀌지 않는다.</summary>
    public void Select(KeySequence? sequence)
    {
        _selected = sequence;
        NotifyAll();
    }

    public async Task SendAsync()
    {
        if (_sending is not null)
        {
            return;
        }

        if (_selected is not { } sequence)
        {
            Show(Ui.Get("sendTest.nothing"));
            return;
        }

        if (!int.TryParse(RepeatText, out var count) || count is < 1 or > TestSender.MaxRepeatCount)
        {
            Show(Ui.Format("sendTest.badRepeat", TestSender.MaxRepeatCount));
            return;
        }

        using var sending = new CancellationTokenSource();
        _sending = sending;
        var sent = 0;
        string status;
        try
        {
            status = isCspRunning()
                ? DescribeResult(await SendAsync(sequence, count, done => sent = done, sending.Token), sequence, sent)
                : Ui.Get("sendTest.cspNotRunning");
        }
        catch (Exception e)
        {
            log.WriteError(nameof(TestSender), e);
            // 시험 중 오류로 앱이 꺼지지 않게 알리고 다시 시도할 수 있게 한다
            status = Ui.Format("sendTest.error", e.Message);
        }

        _sending = null;
        Show(status);
    }

    /// <summary>기다리는 중이면 보내지 않고, 반복하는 중이면 다음 전송부터 멈춘다.</summary>
    public void Cancel()
    {
        _sending?.Cancel();
        NotifyAll();
    }

    private async Task<SendResult> SendAsync(KeySequence sequence, int count, Action<int> onSent, CancellationToken cancel)
    {
        var result = await sender.SendAsync(
            sequence,
            count,
            left => Show(Ui.Format("sendTest.waiting", Math.Ceiling(left.TotalSeconds))),
            sent =>
            {
                onSent(sent);
                Show(Ui.Format("sendTest.progress", count, sent));
            },
            cancel);
        if (result is SendResult.TimedOut or SendResult.Canceled)
        {
            var reason = result == SendResult.TimedOut ? "CSP가 활성 창이 되지 않음" : "사용자가 취소함";
            log.Write("skip", new { source = TestSender.Source, target = sequence.Name, reason });
        }

        return result;
    }

    private static string DescribeResult(SendResult result, KeySequence sequence, int sent)
    {
        var text = result switch
        {
            SendResult.Sent => Ui.Format("sendTest.sent", DateTime.Now, sent, sequence.Name),
            SendResult.TimedOut => Ui.Get("sendTest.timedOut"),
            SendResult.NotActive => Ui.Get("sendTest.notActive"),
            SendResult.Busy => Ui.Get("sendTest.busy"),
            SendResult.Canceled => Ui.Get("sendTest.canceled"),
            _ => Ui.Get("sendTest.rejected"),
        };
        return result == SendResult.Sent || sent == 0 ? text : Ui.Format("sendTest.sentBefore", text, sent);
    }

    private void Show(string status)
    {
        StatusText = status;
        NotifyAll();
    }

    private void NotifyAll() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
}

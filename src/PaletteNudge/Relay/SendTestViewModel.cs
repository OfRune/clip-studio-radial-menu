using System.ComponentModel;
using PaletteNudge.Logging;

namespace PaletteNudge.Relay;

/// <summary>키 전송 시험 영역의 상태.</summary>
internal sealed class SendTestViewModel(TestSender sender, RelayService relay, Func<bool> isCspRunning, LogService log)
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
        ? $"보낼 키: {keys.KeysText}  →  {keys.Name}"
        : "도구 목록에서 키 순서가 있는 서브툴을 고르세요";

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
            Show("보낼 서브툴이 없습니다. 도구 목록에서 키 순서가 있는 서브툴을 먼저 고르세요");
            return;
        }

        if (!int.TryParse(RepeatText, out var count) || count is < 1 or > TestSender.MaxRepeatCount)
        {
            Show($"반복 횟수는 1~{TestSender.MaxRepeatCount} 사이의 숫자로 적어 주세요");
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
                : "CSP가 실행 중이 아닙니다. CSP를 먼저 실행해 주세요";
        }
        catch (Exception e)
        {
            log.WriteError(nameof(TestSender), e);
            // 시험 중 오류로 앱이 꺼지지 않게 알리고 다시 시도할 수 있게 한다
            status = $"보내는 중 오류가 났습니다: {e.Message}";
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
            left => Show($"CSP 창으로 바꿔 주세요. {Math.Ceiling(left.TotalSeconds)}초 남음"),
            sent =>
            {
                onSent(sent);
                Show($"{count}번 중 {sent}번 보냈습니다");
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
            SendResult.Sent => $"보냈습니다({DateTime.Now:HH:mm:ss}, {sent}번): {sequence.Name}. CSP에서 도구가 바뀌었는지 직접 확인하세요",
            SendResult.TimedOut => "CSP가 활성 창이 되지 않아 보내지 않았습니다",
            SendResult.NotActive => "CSP가 활성 창이 아니게 되어 멈췄습니다",
            SendResult.Busy => "앞의 전송이 끝나지 않아 보내지 않았습니다",
            SendResult.Canceled => "취소했습니다",
            _ => "Windows가 키 입력을 받아들이지 않았습니다",
        };
        return result == SendResult.Sent || sent == 0 ? text : $"{text}. 그 전에 {sent}번 보냈습니다";
    }

    private void Show(string status)
    {
        StatusText = status;
        NotifyAll();
    }

    private void NotifyAll() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
}

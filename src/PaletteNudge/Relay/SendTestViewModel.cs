using System.ComponentModel;
using PaletteNudge.Logging;

namespace PaletteNudge.Relay;

/// <summary>키 전송 시험 영역의 상태.</summary>
internal sealed class SendTestViewModel(TestSender sender, RelayService relay, LogService log) : INotifyPropertyChanged
{
    private static readonly int[] UsualGaps = [0, 5, 10, 20, 30, 50, 100];

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>사용자가 키 사이 간격을 바꿨다.</summary>
    public event EventHandler? GapChanged;

    private KeySequence? _selected;
    private bool _isSending;

    public bool CanSend => !_isSending && _selected is not null;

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

    public string StatusText { get; private set; } = "";

    /// <summary>보낼 키 순서를 바꾼다. 이미 기다리는 중인 전송은 바뀌지 않는다.</summary>
    public void Select(KeySequence? sequence)
    {
        _selected = sequence;
        NotifyAll();
    }

    public async Task SendAsync()
    {
        if (_isSending || _selected is not { } sequence)
        {
            return;
        }

        Update(isSending: true, "");
        try
        {
            var result = await sender.SendAsync(
                sequence,
                left => Update(isSending: true, $"CSP 창으로 바꿔 주세요. {Math.Ceiling(left.TotalSeconds)}초 남음"));
            if (result == SendResult.TimedOut)
            {
                log.Write("skip", new { source = TestSender.Source, target = sequence.Name, reason = "CSP가 활성 창이 되지 않음" });
            }

            Update(isSending: false, result switch
            {
                SendResult.Sent => $"보냈습니다({DateTime.Now:HH:mm:ss}): {sequence.Name}",
                SendResult.TimedOut => "CSP가 활성 창이 되지 않아 보내지 않았습니다",
                SendResult.NotActive => "CSP가 활성 창이 아니게 되어 멈췄습니다",
                SendResult.Busy => "앞의 전송이 끝나지 않아 보내지 않았습니다",
                _ => "Windows가 키 입력을 받아들이지 않았습니다",
            });
        }
        catch (Exception e)
        {
            log.WriteError(nameof(TestSender), e);
            // 시험 중 오류로 앱이 꺼지지 않게 알리고 다시 시도할 수 있게 한다
            Update(isSending: false, $"보내는 중 오류가 났습니다: {e.Message}");
        }
    }

    private void Update(bool isSending, string status)
    {
        if (isSending == _isSending && status == StatusText)
        {
            return;
        }

        _isSending = isSending;
        StatusText = status;
        NotifyAll();
    }

    private void NotifyAll() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
}

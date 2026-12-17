using System.ComponentModel;
using PaletteNudge.Logging;

namespace PaletteNudge.Relay;

/// <summary>키 전송 시험 영역의 상태.</summary>
internal sealed class SendTestViewModel(TestSender sender, ActionLog log) : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    public IReadOnlyList<KeySequence> Sequences => KeySequence.Samples;

    public KeySequence Selected { get; set; } = KeySequence.Samples[0];

    public bool CanSend { get; private set; } = true;

    public string StatusText { get; private set; } = "";

    public async Task SendAsync()
    {
        if (!CanSend)
        {
            return;
        }

        var sequence = Selected;
        Update(canSend: false, "");
        try
        {
            var result = await sender.SendAsync(
                sequence,
                left => Update(canSend: false, $"CSP 창으로 바꿔 주세요. {Math.Ceiling(left.TotalSeconds)}초 남음"));
            if (result == SendResult.TimedOut)
            {
                log.Write("skip", new { source = "test", target = sequence.Name, reason = "CSP가 활성 창이 되지 않음" });
            }

            Update(canSend: true, result switch
            {
                SendResult.Sent => $"보냈습니다({DateTime.Now:HH:mm:ss}): {sequence.Name}",
                SendResult.TimedOut => "CSP가 활성 창이 되지 않아 보내지 않았습니다",
                _ => "Windows가 키 입력을 받아들이지 않았습니다",
            });
        }
        catch (Exception e)
        {
            log.Write("error", new { call = nameof(TestSender), message = e.Message });
            // 시험 중 오류로 앱이 꺼지지 않게 알리고 다시 시도할 수 있게 한다
            Update(canSend: true, $"보내는 중 오류가 났습니다: {e.Message}");
        }
    }

    private void Update(bool canSend, string status)
    {
        if (canSend == CanSend && status == StatusText)
        {
            return;
        }

        CanSend = canSend;
        StatusText = status;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
    }
}

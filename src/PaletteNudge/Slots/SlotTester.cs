using PaletteNudge.Relay;
using PaletteNudge.Strings;

namespace PaletteNudge.Slots;

/// <summary>
/// 슬롯 줄의 시험 전송(FR-016, FR-043). CSP 창을 앞으로 가져오려고 시도한 뒤, CSP가 활성 창이 되면 그 슬롯의 연결을 한 번 보낸다.
/// 한 번에 한 슬롯만 시험한다.
/// </summary>
/// <param name="isCspRunning">CSP가 실행 중인지.</param>
/// <param name="bringCspForward">CSP 창을 앞으로 가져오려고 시도한다. Windows가 막으면 사용자가 CSP 창을 누른다.</param>
internal sealed class SlotTester(TestSender sender, Func<bool> isCspRunning, Action bringCspForward)
{
    private SlotRow? _testing;
    private CancellationTokenSource? _cancel;

    /// <summary>시험 중인 슬롯이 바뀌었다. 다른 슬롯의 버튼을 막거나 풀 때 쓴다.</summary>
    public event EventHandler? TestingChanged;

    /// <summary>시험 중인 슬롯. 없으면 null.</summary>
    public SlotRow? Testing => _testing;

    /// <summary>슬롯을 시험한다. 그 슬롯을 시험하는 중이면 취소하고, 다른 슬롯을 시험하는 중이면 아무것도 하지 않는다.</summary>
    public async Task TestAsync(SlotRow slot)
    {
        if (_testing is not null)
        {
            if (_testing == slot)
            {
                _cancel?.Cancel();
            }

            return;
        }

        if (FindReasonNotToSend(slot) is { } reason)
        {
            slot.SetTestText(reason);
            return;
        }

        using var cancel = new CancellationTokenSource();
        (_testing, _cancel) = (slot, cancel);
        TestingChanged?.Invoke(this, EventArgs.Empty);
        try
        {
            bringCspForward();
            var result = await sender.SendAsync(
                slot.Keys!,
                left => slot.SetTestText(Ui.Format("test.waiting", (int)Math.Ceiling(left.TotalSeconds))),
                cancel.Token);
            slot.SetTestText(Describe(result));
        }
        finally
        {
            (_testing, _cancel) = (null, null);
            TestingChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private string? FindReasonNotToSend(SlotRow slot) =>
        slot.Link is null ? Ui.Get("test.noLink")
        : slot.Keys is null ? Ui.Get("test.cannotSend")
        : !isCspRunning() ? Ui.Get("test.notRunning")
        : null;

    private static string Describe(SendResult result) => result switch
    {
        SendResult.Sent => Ui.Get("test.sent"),
        SendResult.TimedOut => Ui.Get("test.timedOut"),
        SendResult.Canceled => Ui.Get("test.canceled"),
        SendResult.NotActive => Ui.Get("test.notActive"),
        SendResult.Busy => Ui.Get("test.busy"),
        _ => Ui.Get("test.rejected"),
    };
}

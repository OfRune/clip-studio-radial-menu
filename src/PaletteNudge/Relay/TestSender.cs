using System.Diagnostics;

namespace PaletteNudge.Relay;

/// <summary>CSP가 활성 창이 되기를 기다렸다가 키 순서를 한 번 보낸다(FR-016). 슬롯 줄의 시험 전송(M4)이 쓴다.</summary>
internal sealed class TestSender(
    Func<bool> isCspActive,
    Func<KeySequence, Task<SendResult>> send,
    Func<TimeSpan> now,
    Func<TimeSpan, Task> delay)
{
    internal static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    /// <summary>창을 바꿀 때 누른 키나 마우스 버튼을 뗄 시간. 키 상태를 조회하지 않기 위해 기다린다.</summary>
    internal static readonly TimeSpan SettleTime = TimeSpan.FromSeconds(1);

    /// <summary>로그에 남길 이름.</summary>
    internal const string Source = "test";

    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(50);

    public static TestSender ForWindows(RelayService relay)
    {
        var clock = Stopwatch.StartNew();
        return new TestSender(
            ActiveWindow.IsCsp, sequence => relay.SendAsync(sequence, Source), () => clock.Elapsed, Task.Delay);
    }

    /// <param name="sequence">보낼 키 순서.</param>
    /// <param name="onWaiting">기다리는 동안 남은 시간을 받는다.</param>
    /// <param name="cancel">기다리는 동안 취소하면 보내지 않는다.</param>
    public async Task<SendResult> SendAsync(KeySequence sequence, Action<TimeSpan> onWaiting, CancellationToken cancel) =>
        await WaitForCspAsync(onWaiting, cancel) ?? await send(sequence);

    /// <summary>보내도 되면 null, 아니면 보내지 않는 이유를 돌려준다.</summary>
    private async Task<SendResult?> WaitForCspAsync(Action<TimeSpan> onWaiting, CancellationToken cancel)
    {
        var deadline = now() + Timeout;
        TimeSpan? activeSince = null;
        while (now() < deadline)
        {
            if (cancel.IsCancellationRequested)
            {
                return SendResult.Canceled;
            }

            if (!isCspActive())
            {
                activeSince = null;
            }
            else if (now() - (activeSince ??= now()) >= SettleTime)
            {
                return null;
            }

            onWaiting(deadline - now());
            await delay(PollInterval);
        }

        return SendResult.TimedOut;
    }
}

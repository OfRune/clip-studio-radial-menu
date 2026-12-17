using System.Diagnostics;

namespace PaletteNudge.Relay;

/// <summary>CSP가 활성 창이 되기를 기다렸다가 키 순서를 정한 횟수만큼 보낸다(FR-016).</summary>
internal sealed class TestSender(
    Func<bool> isCspActive,
    Func<KeySequence, Task<SendResult>> send,
    Func<TimeSpan> now,
    Func<TimeSpan, Task> delay)
{
    internal static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    /// <summary>창을 바꿀 때 누른 키나 마우스 버튼을 뗄 시간. 키 상태를 조회하지 않기 위해 기다린다.</summary>
    internal static readonly TimeSpan SettleTime = TimeSpan.FromSeconds(1);

    /// <summary>앞의 전송이 끝나고 다음 전송을 시작할 때까지의 간격.</summary>
    internal static readonly TimeSpan RepeatInterval = TimeSpan.FromMilliseconds(500);

    internal const int MaxRepeatCount = 100;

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
    /// <param name="count">보낼 횟수.</param>
    /// <param name="onWaiting">기다리는 동안 남은 시간을 받는다.</param>
    /// <param name="onSent">한 번 보낼 때마다 지금까지 보낸 횟수를 받는다.</param>
    /// <param name="cancel">취소하면 다음 전송부터 보내지 않는다. 보내고 있던 순서는 끊지 않는다.</param>
    public async Task<SendResult> SendAsync(
        KeySequence sequence, int count, Action<TimeSpan> onWaiting, Action<int> onSent, CancellationToken cancel)
    {
        if (await WaitForCspAsync(onWaiting, cancel) is { } problem)
        {
            return problem;
        }

        for (var sent = 1; sent <= count; sent++)
        {
            if (sent > 1)
            {
                await delay(RepeatInterval);
            }

            if (cancel.IsCancellationRequested)
            {
                return SendResult.Canceled;
            }

            // 기다리는 사이 다른 창으로 바뀌었는지는 send가 보내기 바로 전에 확인한다(RelayService)
            var result = await send(sequence);
            if (result != SendResult.Sent)
            {
                return result;
            }

            onSent(sent);
        }

        return SendResult.Sent;
    }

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

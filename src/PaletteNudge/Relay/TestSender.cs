using System.Diagnostics;
using System.Runtime.InteropServices;
using PaletteNudge.Logging;

namespace PaletteNudge.Relay;

internal enum SendResult
{
    Sent,

    /// <summary>정해진 시간 안에 CSP가 활성 창이 되지 않아 보내지 않았다.</summary>
    TimedOut,

    /// <summary>Windows가 키를 전부 받아들이지 않았다.</summary>
    Rejected,
}

/// <summary>CSP가 활성 창이 되기를 기다렸다가 키 순서를 한 번 보낸다. 다른 프로그램에는 보내지 않는다.</summary>
internal sealed class TestSender(
    Func<bool> isCspActive,
    Func<KeySequence, bool> send,
    Func<TimeSpan> now,
    Func<TimeSpan, Task> delay)
{
    internal static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    /// <summary>창을 바꿀 때 누른 키나 마우스 버튼을 뗄 시간. 키 상태를 조회하지 않기 위해 기다린다.</summary>
    internal static readonly TimeSpan SettleTime = TimeSpan.FromSeconds(1);

    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(50);

    public static TestSender ForWindows(LogService log)
    {
        var clock = Stopwatch.StartNew();
        return new TestSender(ActiveWindow.IsCsp, sequence => Send(sequence, log), () => clock.Elapsed, Task.Delay);
    }

    /// <param name="sequence">보낼 키 순서.</param>
    /// <param name="onWaiting">기다리는 동안 남은 시간을 받는다.</param>
    public async Task<SendResult> SendAsync(KeySequence sequence, Action<TimeSpan> onWaiting)
    {
        var deadline = now() + Timeout;
        TimeSpan? activeSince = null;
        while (now() < deadline)
        {
            if (!isCspActive())
            {
                activeSince = null;
            }
            else if (now() - (activeSince ??= now()) >= SettleTime)
            {
                // 바로 앞의 확인과 전송 사이에 기다리지 않아야 다른 창에 키가 들어가지 않는다
                return send(sequence) ? SendResult.Sent : SendResult.Rejected;
            }

            onWaiting(deadline - now());
            await delay(PollInterval);
        }

        return SendResult.TimedOut;
    }

    private static bool Send(KeySequence sequence, LogService log)
    {
        var start = Stopwatch.GetTimestamp();
        var accepted = NativeMethods.SendKeys(sequence.VirtualKeys);
        // 다른 호출이 오류 코드를 덮어쓰기 전에 바로 읽는다
        var errorCode = Marshal.GetLastPInvokeError();
        var elapsed = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        if (accepted)
        {
            log.Write("relay", new { source = "test", target = sequence.Name, keys = sequence.VirtualKeys, ms = Math.Round(elapsed, 3) });
        }
        else
        {
            log.Write("error", new { call = "SendInput", code = errorCode, target = sequence.Name });
        }

        return accepted;
    }
}

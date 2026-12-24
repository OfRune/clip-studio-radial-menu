using System.Diagnostics;
using System.Runtime.InteropServices;
using PaletteNudge.Logging;

namespace PaletteNudge.Relay;

internal enum SendResult
{
    Sent,

    /// <summary>CSP가 활성 창이 아니라서 보내지 않았거나, 나눠 보내다가 멈췄다.</summary>
    NotActive,

    /// <summary>앞의 전송이 끝나지 않아 버렸다.</summary>
    Busy,

    /// <summary>Windows가 키를 전부 받아들이지 않았다. 다시 보내지 않는다.</summary>
    Rejected,

    /// <summary>시험 전송에서 정해진 시간 안에 CSP가 활성 창이 되지 않아 보내지 않았다.</summary>
    TimedOut,

    /// <summary>시험 전송을 사용자가 취소했다.</summary>
    Canceled,
}

/// <summary>키 순서를 CSP로 보낸다(FR-006). 보내기 바로 전에 CSP가 활성 창인지 확인한다. 한 스레드에서만 부른다.</summary>
/// <param name="send">키 순서를 한 번에 보낸다. 모두 받아들였으면 null, 아니면 Windows 오류 코드를 돌려준다.</param>
internal sealed class RelayService(
    Func<bool> isCspActive,
    Func<KeySequence, int?> send,
    Func<TimeSpan, Task> delay,
    ILog log)
{
    public const int MaxGapMs = 1000;

    private int _gapMs;
    private bool _isSending;

    /// <summary>키 사이 간격(ms). 0이면 한 번에 보낸다. 범위를 벗어난 값은 가까운 끝값으로 바꾼다.</summary>
    public int GapMs
    {
        get => _gapMs;
        set => _gapMs = Math.Clamp(value, 0, MaxGapMs);
    }

    public static RelayService ForWindows(ILog log) => new(ActiveWindow.IsCsp, SendKeys, Task.Delay, log);

    /// <summary>키 순서를 한 번 보낸다. 간격이 0이면 기다리지 않고 바로 보낸다.</summary>
    /// <param name="source">로그에 남길 요청한 곳.</param>
    public async Task<SendResult> SendAsync(KeySequence sequence, string source)
    {
        if (_isSending)
        {
            LogSkip(sequence, source, "앞의 전송이 끝나지 않음", sequence.VirtualKeys.Count);
            return SendResult.Busy;
        }

        _isSending = true;
        try
        {
            // 보내는 도중 설정을 바꿔도 이 순서는 시작할 때의 간격으로 끝낸다
            return await SendAsync(sequence, source, _gapMs);
        }
        finally
        {
            _isSending = false;
        }
    }

    private async Task<SendResult> SendAsync(KeySequence sequence, string source, int gapMs)
    {
        var start = Stopwatch.GetTimestamp();
        var keys = sequence.VirtualKeys;
        // 한 번에 보내야 다른 입력이 사이에 끼지 않는다. 간격을 둘 때만 키마다 나눈다
        var parts = gapMs == 0 ? [sequence]
            : sequence.Steps.Count > 0 ? sequence.Steps
            : keys.Select(key => sequence with { VirtualKeys = [key] }).ToList();
        for (var index = 0; index < parts.Count; index++)
        {
            if (index > 0)
            {
                await delay(TimeSpan.FromMilliseconds(gapMs));
            }

            // 이 확인과 전송 사이에 기다리지 않아야 다른 창에 키가 들어가지 않는다
            if (!isCspActive())
            {
                LogSkip(sequence, source, "CSP가 활성 창이 아님", gapMs == 0 ? keys.Count : keys.Count - index);
                return SendResult.NotActive;
            }

            if (send(parts[index]) is { } errorCode)
            {
                log.Write("error", new { call = "SendInput", code = errorCode, source, target = sequence.Name });
                return SendResult.Rejected;
            }
        }

        var elapsed = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        log.Write("relay", new
        {
            source,
            target = sequence.Name,
            type = sequence.LinkType,
            uuid = sequence.TargetUuid,
            shared = sequence.Shared,
            keys = sequence.Steps.Count > 0
                ? sequence.Steps.SelectMany(step => step.Modifiers.Concat(step.VirtualKeys))
                : sequence.Modifiers.Concat(keys),
            gapMs,
            ms = Math.Round(elapsed, 3),
        });
        return SendResult.Sent;
    }

    private void LogSkip(KeySequence sequence, string source, string reason, int unsentKeys) =>
        log.Write("skip", new { source, target = sequence.Name, reason, unsentKeys });

    private static int? SendKeys(KeySequence sequence) =>
        // 다른 호출이 오류 코드를 덮어쓰기 전에 바로 읽는다
        NativeMethods.SendKeys(sequence.Steps.Count > 0 ? [.. sequence.Steps.Select(StepOf)] : [StepOf(sequence)])
            ? null
            : Marshal.GetLastPInvokeError();

    private static (IReadOnlyList<ushort> VirtualKeys, IReadOnlyList<ushort> Modifiers) StepOf(KeySequence sequence) =>
        (sequence.VirtualKeys, sequence.Modifiers);
}

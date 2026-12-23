using PaletteNudge.Logging;
using PaletteNudge.Relay;

namespace PaletteNudge.Slots;

/// <summary>슬롯 키를 받아 그 슬롯에 연결된 키 순서를 보낸다(FR-006). 등록 번호는 슬롯 번호와 같다.</summary>
internal sealed class SlotKeyReceiver
{
    /// <summary>
    /// 같은 슬롯 키를 보낸 뒤 (보낸 키 수 × 이 시간) 안에 다시 누르면 보내지 않는다(main-app design D25). 같은 목표를 다시 보내도
    /// 결과가 같고, 연타하면 CSP가 처리하지 못한 키가 입력 큐에 쌓여 손을 뗀 뒤에도 서브툴이 계속 바뀐다.
    /// CSP가 키 하나를 처리하는 데 걸리는 시간에 맞춘다.
    /// </summary>
    public static readonly TimeSpan RepeatWindowPerKey = TimeSpan.FromMilliseconds(50);

    /// <summary>보낸 슬롯 키를 뗐는지 확인하는 간격. 키를 누르고 있는 동안에만 확인한다.</summary>
    public static readonly TimeSpan ReleaseCheckInterval = TimeSpan.FromMilliseconds(30);

    private readonly SlotListViewModel _slots;
    private readonly HotkeyService _hotkeys;
    private readonly Func<bool> _isMouseButtonDown;
    private readonly Func<KeySequence, string, Task<SendResult>> _send;
    private readonly ILog _log;
    private readonly Func<TimeSpan> _now;
    private readonly Dictionary<int, (KeySequence Keys, TimeSpan At)> _sent = [];
    private readonly Func<int, bool> _isKeyDown;
    private readonly Func<TimeSpan, Task> _delay;

    /// <summary>보낸 뒤 아직 떼지 않은 슬롯 번호.</summary>
    private readonly HashSet<int> _held = [];

    /// <param name="isMouseButtonDown">마우스 버튼이 지금 눌려 있는지.</param>
    /// <param name="send">키 순서를 보낸다. 두 번째 값은 로그에 남길 요청한 곳이다.</param>
    /// <param name="now">지금 시각. 앱이 켜진 뒤 흐른 시간이면 된다. 시험에서는 흉내 낸다.</param>
    /// <param name="isKeyDown">가상 키가 지금 눌려 있는지.</param>
    /// <param name="delay">기다린다. 시험에서는 흉내 낸다.</param>
    public SlotKeyReceiver(
        SlotListViewModel slots,
        HotkeyService hotkeys,
        Func<bool> isMouseButtonDown,
        Func<KeySequence, string, Task<SendResult>> send,
        ILog log,
        Func<TimeSpan> now,
        Func<int, bool> isKeyDown,
        Func<TimeSpan, Task> delay)
    {
        (_slots, _hotkeys, _isMouseButtonDown, _send, _log, _now) = (slots, hotkeys, isMouseButtonDown, send, log, now);
        (_isKeyDown, _delay) = (isKeyDown, delay);
        hotkeys.RegistrationTried += ShowRegistration;
        hotkeys.Pressed += async number => await ReceiveAsync(number);
        slots.Changed += (_, _) => UpdateKeys();
        UpdateKeys();
    }

    /// <summary>슬롯 키로 키 순서를 보냈다. 값은 슬롯 번호다(mapping-overlay FR-010).</summary>
    public event Action<int>? Sent;

    /// <summary>CSP가 활성 창이 되거나 아니게 되었을 때 슬롯 키를 등록하거나 푼다.</summary>
    public void SetCspActive(bool isActive)
    {
        _hotkeys.SetActive(isActive);
        _log.Write("csp", new { active = isActive, registeredSlots = _hotkeys.Registered.Where(IsSlot).ToArray() });
    }

    internal async Task ReceiveAsync(int number)
    {
        if (!IsSlot(number))
        {
            return;
        }

        var source = $"slot{number}";
        // MOD_NOREPEAT로 등록해도 앱이 그사이 다른 키를 보내면 Windows가 첫 자동 반복을 새로 누른 것으로 본다
        if (_held.Contains(number))
        {
            _log.Write("skip", new { source, reason = "슬롯 키를 누르고 있음" });
            return;
        }

        // 마우스 버튼을 누른 채 보내면 CSP가 서브툴을 바꾸지 않고, 획을 긋는 중일 수도 있다(FR-006)
        if (_isMouseButtonDown())
        {
            _log.Write("skip", new { source, reason = "마우스 버튼이 눌려 있음" });
            return;
        }

        var slot = FindSlot(number);
        if (slot.Keys is not { } keys)
        {
            _log.Write("skip", new { source, reason = slot.Link is null ? "연결이 비어 있음" : slot.LinkProblemText });
            return;
        }

        // 그사이 연결이 바뀌었으면 목표가 다르므로 보낸다
        if (_sent.TryGetValue(number, out var sent) && sent.Keys.VirtualKeys.SequenceEqual(keys.VirtualKeys) && _now() - sent.At < RepeatWindowPerKey * keys.VirtualKeys.Count)
        {
            _log.Write("skip", new { source, reason = "같은 슬롯 키를 방금 보냄" });
            return;
        }

        try
        {
            if (await _send(keys, source) == SendResult.Sent)
            {
                // 키 사이 간격이 있으면 보내는 데 시간이 걸리므로 다 보낸 때부터 잰다
                _sent[number] = (keys, _now());
                Sent?.Invoke(number);
                if (slot.VirtualKey is { } virtualKey)
                {
                    _ = WaitForReleaseAsync(number, virtualKey);
                }
            }
        }
        catch (Exception e)
        {
            // 한 번 보내지 못했다고 앱이 꺼지면 안 된다
            _log.WriteError(nameof(SlotKeyReceiver), e);
        }
    }

    private async Task WaitForReleaseAsync(int number, int virtualKey)
    {
        _held.Add(number);
        try
        {
            while (_isKeyDown(virtualKey))
            {
                await _delay(ReleaseCheckInterval);
            }
        }
        finally
        {
            _held.Remove(number);
        }
    }

    /// <summary>슬롯 키의 번호인지. 퀵슬롯 키도 같은 곳에 등록하지만 따로 처리한다.</summary>
    private static bool IsSlot(int number) => number is >= 1 and <= SlotListViewModel.SlotCount;

    private SlotRow FindSlot(int number) => _slots.Slots.First(slot => slot.Number == number);

    private void UpdateKeys()
    {
        foreach (var slot in _slots.Slots)
        {
            _hotkeys.SetKey(slot.Number, slot.VirtualKey);
        }
    }

    private void ShowRegistration(int number, int? errorCode)
    {
        if (!IsSlot(number))
        {
            return;
        }

        var slot = FindSlot(number);
        if (errorCode is not null && !slot.IsKeyTaken)
        {
            // CSP로 돌아올 때마다 다시 시도하므로, 이어지는 실패는 한 번만 남긴다
            _log.Write("error", new { call = "RegisterHotKey", code = errorCode, source = $"slot{number}" });
        }

        slot.IsKeyTaken = errorCode is not null;
    }
}

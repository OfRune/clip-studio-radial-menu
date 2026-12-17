using PaletteNudge.Logging;
using PaletteNudge.Relay;

namespace PaletteNudge.Slots;

/// <summary>슬롯 키를 받아 그 슬롯에 연결된 키 순서를 보낸다(FR-006). 등록 번호는 슬롯 번호와 같다.</summary>
internal sealed class SlotKeyReceiver
{
    private readonly SlotListViewModel _slots;
    private readonly HotkeyService _hotkeys;
    private readonly Func<int, KeySequence?> _findKeys;
    private readonly Func<bool> _isMouseButtonDown;
    private readonly Func<KeySequence, string, Task<SendResult>> _send;
    private readonly LogService _log;

    /// <param name="findKeys">슬롯 번호로 연결된 키 순서를 찾는다. 연결이 없으면 null.</param>
    /// <param name="isMouseButtonDown">마우스 버튼이 지금 눌려 있는지.</param>
    /// <param name="send">키 순서를 보낸다. 두 번째 값은 로그에 남길 요청한 곳이다.</param>
    public SlotKeyReceiver(
        SlotListViewModel slots,
        HotkeyService hotkeys,
        Func<int, KeySequence?> findKeys,
        Func<bool> isMouseButtonDown,
        Func<KeySequence, string, Task<SendResult>> send,
        LogService log)
    {
        (_slots, _hotkeys, _findKeys, _isMouseButtonDown, _send, _log) = (slots, hotkeys, findKeys, isMouseButtonDown, send, log);
        hotkeys.RegistrationTried += ShowRegistration;
        hotkeys.Pressed += async number => await ReceiveAsync(number);
        slots.Changed += (_, _) => UpdateKeys();
        UpdateKeys();
    }

    /// <summary>CSP가 활성 창이 되거나 아니게 되었을 때 슬롯 키를 등록하거나 푼다.</summary>
    public void SetCspActive(bool isActive)
    {
        _hotkeys.SetActive(isActive);
        _log.Write("csp", new { active = isActive, registeredSlots = _hotkeys.Registered.ToArray() });
    }

    internal async Task ReceiveAsync(int number)
    {
        var source = $"slot{number}";
        // 마우스 버튼을 누른 채 보내면 CSP가 서브툴을 바꾸지 않고, 획을 긋는 중일 수도 있다(FR-006)
        if (_isMouseButtonDown())
        {
            _log.Write("skip", new { source, reason = "마우스 버튼이 눌려 있음" });
            return;
        }

        if (_findKeys(number) is not { } keys)
        {
            _log.Write("skip", new { source, reason = "연결이 비어 있음" });
            return;
        }

        try
        {
            await _send(keys, source);
        }
        catch (Exception e)
        {
            // 한 번 보내지 못했다고 앱이 꺼지면 안 된다
            _log.WriteError(nameof(SlotKeyReceiver), e);
        }
    }

    private void UpdateKeys()
    {
        foreach (var slot in _slots.Slots)
        {
            _hotkeys.SetKey(slot.Number, slot.VirtualKey);
        }
    }

    private void ShowRegistration(int number, int? errorCode)
    {
        var slot = _slots.Slots.First(slot => slot.Number == number);
        if (errorCode is not null && !slot.IsKeyTaken)
        {
            // CSP로 돌아올 때마다 다시 시도하므로, 이어지는 실패는 한 번만 남긴다
            _log.Write("error", new { call = "RegisterHotKey", code = errorCode, source = $"slot{number}" });
        }

        slot.IsKeyTaken = errorCode is not null;
    }
}

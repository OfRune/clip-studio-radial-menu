using PaletteNudge.Logging;
using PaletteNudge.Relay;
using PaletteNudge.Slots;

namespace PaletteNudge.QuickSlot;

/// <summary>원을 그리는 창. 시험에서는 흉내 낸다.</summary>
internal interface IQuickSlotView
{
    /// <summary>커서를 가운데에 두고 원을 보인다.</summary>
    /// <returns>화면에 놓인 원의 위치.</returns>
    QuickSlotCircle Open(IReadOnlyList<QuickSlotTarget> targets, (int X, int Y) cursor);

    void Highlight(int? number);

    void Hide();
}

/// <summary>원형 퀵슬롯이 Windows에 묻는 것. 물을 때의 상태만 보고 저장하지 않는다(key-relay FR-007의 예외).</summary>
internal sealed record QuickSlotProbes(
    Func<bool> IsCspActive, Func<int, bool> IsKeyDown, Func<bool> IsMouseButtonDown, Func<(int X, int Y)> GetCursor);

/// <summary>퀵슬롯 키를 누르고 있는 동안 원을 보이고, 떼면 커서 쪽 조각의 슬롯을 실행한다(ui-ux FR-037~040).</summary>
internal sealed class QuickSlotService
{
    /// <summary>퀵슬롯 키의 등록 번호. 1~8은 슬롯 키가 쓴다.</summary>
    public const int HotkeyId = SlotListViewModel.SlotCount + 1;

    /// <summary>키를 뗐는지와 커서 위치를 확인하는 간격. 원이 열려 있는 동안에만 확인한다.</summary>
    public static readonly TimeSpan CheckInterval = TimeSpan.FromMilliseconds(15);

    /// <summary>
    /// 커서가 이만큼(물리 픽셀) 움직이기 전에는 조각을 고르지 않는다. 화면 가장자리에서는 원이 안쪽으로 밀려
    /// 커서가 처음부터 조각 위에 있으므로, 키를 눌렀다 떼기만 해도 슬롯이 실행되는 것을 막는다.
    /// </summary>
    public const int StartDistance = 8;

    private const string Source = "quickSlot";

    // Shift, Ctrl, Alt, 왼쪽 Win, 오른쪽 Win
    private static readonly int[] ModifierKeys = [0x10, 0x11, 0x12, 0x5B, 0x5C];

    private readonly SlotListViewModel _slots;
    private readonly HotkeyService _hotkeys;
    private readonly IQuickSlotView _view;
    private readonly QuickSlotProbes _probes;
    private readonly Func<KeySequence, string, Task<SendResult>> _send;
    private readonly ILog _log;
    private readonly Func<TimeSpan> _now;
    private readonly Func<TimeSpan, Task> _delay;
    private bool _isHeld;

    /// <param name="send">키 순서를 보낸다. 두 번째 값은 로그에 남길 요청한 곳이다.</param>
    /// <param name="now">지금 시각. 앱이 켜진 뒤 흐른 시간이면 된다.</param>
    public QuickSlotService(
        SlotListViewModel slots,
        HotkeyService hotkeys,
        IQuickSlotView view,
        QuickSlotProbes probes,
        Func<KeySequence, string, Task<SendResult>> send,
        ILog log,
        Func<TimeSpan> now,
        Func<TimeSpan, Task> delay)
    {
        (_slots, _hotkeys, _view, _probes, _send, _log, _now, _delay) = (slots, hotkeys, view, probes, send, log, now, delay);
        hotkeys.RegistrationTried += ShowRegistration;
        hotkeys.Pressed += async id => await ReceiveAsync(id);
        slots.Changed += (_, _) => UpdateKey();
        UpdateKey();
    }

    /// <summary>고른 슬롯의 키 순서를 보냈다. 값은 슬롯 번호다(mapping-overlay FR-010).</summary>
    public event Action<int>? Sent;

    internal async Task ReceiveAsync(int id)
    {
        // 누르고 있는 동안의 자동 반복은 새로 누른 것이 아니다
        if (id != HotkeyId || _isHeld || _slots.QuickSlotKey.VirtualKey is not { } virtualKey)
        {
            return;
        }

        _isHeld = true;
        try
        {
            if (await PickAsync(virtualKey) is { } target)
            {
                await RunAsync(target);
            }
        }
        catch (Exception e)
        {
            // 한 번 실패했다고 앱이 꺼지면 안 된다
            _log.WriteError(nameof(QuickSlotService), e);
        }
        finally
        {
            _isHeld = false;
        }
    }

    /// <summary>키를 뗄 때까지 원을 보인다.</summary>
    /// <returns>떼는 순간 고른 슬롯. 고르지 않았거나 실행하면 안 되면 null.</returns>
    private async Task<QuickSlotTarget?> PickAsync(int virtualKey)
    {
        if (!_probes.IsCspActive())
        {
            return null;
        }

        var pressedAt = _now();
        IReadOnlyList<QuickSlotTarget> targets = [.. _slots.Slots.Select(QuickSlotTarget.Of)];
        var start = _probes.GetCursor();
        int? picked = null;
        var hasMoved = false;
        TimeSpan lastDownAt;
        var isOpen = true;
        try
        {
            var circle = _view.Open(targets, start);
            _log.Write(Source, new { state = "open", openMs = ToMs(_now() - pressedAt) });
            lastDownAt = _now();
            while (_probes.IsKeyDown(virtualKey))
            {
                lastDownAt = _now();
                if (isOpen && !_probes.IsCspActive())
                {
                    // 닫은 뒤에도 키를 뗄 때까지 기다려서, 누른 채 CSP로 돌아와도 다시 열리지 않게 한다
                    isOpen = false;
                    _view.Hide();
                    LogSkip("CSP가 활성 창이 아님");
                }

                if (isOpen)
                {
                    var cursor = _probes.GetCursor();
                    hasMoved |= Math.Max(Math.Abs(cursor.X - start.X), Math.Abs(cursor.Y - start.Y)) >= StartDistance;
                    picked = hasMoved ? circle.PieceAt(cursor) : null;
                    _view.Highlight(picked);
                }

                await _delay(CheckInterval);
            }
        }
        finally
        {
            _view.Hide();
        }

        if (!isOpen)
        {
            return null;
        }

        var releaseDelayMs = ToMs(_now() - lastDownAt);
        if (picked is not { } number)
        {
            _log.Write(Source, new { state = "cancel", releaseDelayMs });
            return null;
        }

        var target = targets[number - 1];
        if (!CanRun(target))
        {
            return null;
        }

        _log.Write(Source, new { state = "pick", slot = number, releaseDelayMs });
        return target;
    }

    /// <summary>떼는 순간의 상태로 실행해도 되는지 확인하고, 안 되면 이유를 로그에 남긴다(FR-038).</summary>
    private bool CanRun(QuickSlotTarget target)
    {
        if (!_probes.IsCspActive())
        {
            LogSkip("CSP가 활성 창이 아님", target.Number);
            return false;
        }

        if (ModifierKeys.Any(_probes.IsKeyDown))
        {
            LogSkip("수정키가 눌려 있음", target.Number);
            return false;
        }

        if (_probes.IsMouseButtonDown())
        {
            LogSkip("마우스 버튼이 눌려 있음", target.Number);
            return false;
        }

        if (target.Keys is null)
        {
            LogSkip(target.Problem == "" ? "연결이 비어 있음" : target.Problem, target.Number);
            return false;
        }

        return true;
    }

    private async Task RunAsync(QuickSlotTarget target)
    {
        if (await _send(target.Keys!, $"{Source}{target.Number}") == SendResult.Sent)
        {
            Sent?.Invoke(target.Number);
        }
    }

    private void LogSkip(string reason, int? slot = null) => _log.Write("skip", new { source = $"{Source}{slot}", reason });

    private static long ToMs(TimeSpan time) => (long)Math.Round(time.TotalMilliseconds);

    private void UpdateKey() => _hotkeys.SetKey(HotkeyId, _slots.QuickSlotKey.VirtualKey);

    private void ShowRegistration(int id, int? errorCode)
    {
        if (id != HotkeyId)
        {
            return;
        }

        if (errorCode is not null && !_slots.QuickSlotKey.IsKeyTaken)
        {
            // CSP로 돌아올 때마다 다시 시도하므로, 이어지는 실패는 한 번만 남긴다
            _log.Write("error", new { call = "RegisterHotKey", code = errorCode, source = Source });
        }

        _slots.QuickSlotKey.IsKeyTaken = errorCode is not null;
    }
}

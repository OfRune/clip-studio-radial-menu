using PaletteNudge.Logging;
using PaletteNudge.Presets;
using PaletteNudge.Relay;
using PaletteNudge.Slots;

namespace PaletteNudge.QuickSlot;

/// <summary>원을 그리는 창. 시험에서는 흉내 낸다.</summary>
internal interface IQuickSlotView
{
    /// <summary>원 위에서 펜이나 마우스 왼쪽 버튼을 눌렀다. 값은 조각 번호이고 가운데면 null.</summary>
    event Action<int?>? Pressed;

    /// <summary>원 위에서 뗐다. 값은 뗀 곳의 조각 번호이고 가운데면 null.</summary>
    event Action<int?>? Released;

    /// <summary>휠이나 버튼으로 세트를 넘겼다. 다음 세트는 1, 이전 세트는 -1이다(FR-054).</summary>
    event Action<int>? SetMoved;

    /// <summary>세트 목록에서 골랐다. 값은 세트 이름이다.</summary>
    event Action<string>? SetPicked;

    /// <summary>세트 목록을 펼쳤는지. 조각을 덮으므로 그동안은 조각을 고르지 않는다.</summary>
    bool IsListOpen { get; }

    /// <summary>커서를 가운데에 두고 원을 보인다.</summary>
    /// <returns>화면에 놓인 원의 위치.</returns>
    QuickSlotCircle Open(IReadOnlyList<QuickSlotTarget> targets, QuickSlotSets sets, (int X, int Y) cursor);

    /// <summary>열린 원의 조각과 세트 이름을 바꾼다.</summary>
    void Show(IReadOnlyList<QuickSlotTarget> targets, QuickSlotSets sets);

    void Highlight(int? number);

    void Hide();
}

/// <summary>원형 퀵슬롯이 Windows에 묻는 것. 물을 때의 상태만 보고 저장하지 않는다(key-relay FR-007의 예외).</summary>
internal sealed record QuickSlotProbes(
    Func<bool> IsCspActive, Func<int, bool> IsKeyDown, Func<bool> IsMouseButtonDown, Func<(int X, int Y)> GetCursor);

/// <summary>
/// 퀵슬롯 키를 누르고 있는 동안 원을 보이고, 떼면 커서 쪽 조각의 슬롯을 실행한다(ui-ux FR-037~040).
/// 가운데에서 짧게 눌렀다 떼면 원을 열어 두고, 조각을 누르면 실행한다(FR-053).
/// 원에서 세트를 넘기면 조각도 새 세트로 바뀐다(FR-054).
/// </summary>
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

    /// <summary>조각을 고르지 않고 이 시간 안에 키를 떼면 원을 열어 둔다(FR-053).</summary>
    public static readonly TimeSpan ToggleLimit = TimeSpan.FromSeconds(0.3);

    /// <summary>열어 둔 원의 조각을 이만큼 누르고 있으면 짧게 누른 것으로 보지 않는다(FR-051, FR-053).</summary>
    public static readonly TimeSpan LongPress = TimeSpan.FromSeconds(0.5);

    /// <summary>펜을 뗀 것이 버튼 상태에 늦게 나타날 수 있어, 조각을 누르고 뗀 뒤 버튼이 풀리기를 기다리는 시간.</summary>
    public static readonly TimeSpan ButtonReleaseWait = TimeSpan.FromSeconds(0.1);

    private const string Source = "quickSlot";

    // Shift, Ctrl, Alt, 왼쪽 Win, 오른쪽 Win
    private static readonly int[] ModifierKeys = [0x10, 0x11, 0x12, 0x5B, 0x5C];

    private readonly SlotListViewModel _slots;
    private readonly PresetListViewModel _presets;
    private readonly HotkeyService _hotkeys;
    private readonly IQuickSlotView _view;
    private readonly QuickSlotProbes _probes;
    private readonly Func<KeySequence, string, Task<SendResult>> _send;
    private readonly ILog _log;
    private readonly Func<TimeSpan> _now;
    private readonly Func<TimeSpan, Task> _delay;
    private State _state;

    /// <summary>열린 원의 조각들. 원에서 세트를 넘길 때만 바뀐다(FR-040).</summary>
    private IReadOnlyList<QuickSlotTarget> _targets = [];

    /// <summary>열어 둔 원에서 누르고 있는 조각과 누른 시각.</summary>
    private (int Number, TimeSpan At)? _press;

    /// <summary>열어 둔 원에서 짧게 눌렀다 뗀 조각과 뗀 시각.</summary>
    private (int Number, TimeSpan At)? _click;

    /// <summary>열어 둔 원을 닫게 한 키. 로그에 남길 이유(again, slotKey)이고 없으면 null.</summary>
    private string? _closingKey;

    /// <param name="send">키 순서를 보낸다. 두 번째 값은 로그에 남길 요청한 곳이다.</param>
    /// <param name="now">지금 시각. 앱이 켜진 뒤 흐른 시간이면 된다.</param>
    public QuickSlotService(
        SlotListViewModel slots,
        PresetListViewModel presets,
        HotkeyService hotkeys,
        IQuickSlotView view,
        QuickSlotProbes probes,
        Func<KeySequence, string, Task<SendResult>> send,
        ILog log,
        Func<TimeSpan> now,
        Func<TimeSpan, Task> delay)
    {
        (_slots, _presets) = (slots, presets);
        (_hotkeys, _view, _probes, _send, _log, _now, _delay) = (hotkeys, view, probes, send, log, now, delay);
        hotkeys.RegistrationTried += ShowRegistration;
        hotkeys.Pressed += async id => await ReceiveAsync(id);
        slots.Changed += (_, _) => UpdateKey();
        view.Pressed += number => _press = _state == State.Open && number is { } piece ? (piece, _now()) : null;
        view.Released += Release;
        view.SetMoved += step => SwitchSet(() => _presets.Move(step));
        view.SetPicked += name => SwitchSet(() => _presets.Apply(name));
        UpdateKey();
    }

    private enum State
    {
        Closed,

        /// <summary>퀵슬롯 키를 누르고 있어 원이 열려 있다.</summary>
        Held,

        /// <summary>키를 뗐지만 원을 열어 두었다.</summary>
        Open,

        /// <summary>원을 닫고 고른 슬롯을 실행하거나 키를 떼기를 기다린다.</summary>
        Closing,
    }

    /// <summary>고른 슬롯의 키 순서를 보냈다. 값은 슬롯 번호다(mapping-overlay FR-010).</summary>
    public event Action<int>? Sent;

    /// <summary>열어 둔 원에서 연결이 없는 조각을 눌렀다. 값은 슬롯 번호이고, 원은 이미 닫혔다(FR-053).</summary>
    public event Action<int>? EmptyClicked;

    internal async Task ReceiveAsync(int id)
    {
        if (_state == State.Open)
        {
            // 슬롯 키는 SlotKeyReceiver가 평소처럼 실행한다
            _closingKey = id == HotkeyId ? "again" : "slotKey";
            return;
        }

        // 누르고 있는 동안의 자동 반복은 새로 누른 것이 아니다
        if (id != HotkeyId || _state != State.Closed || _slots.QuickSlotKey.VirtualKey is not { } virtualKey)
        {
            return;
        }

        _state = State.Held;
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
            _state = State.Closed;
        }
    }

    /// <summary>원을 열고 닫을 때까지 기다린다.</summary>
    /// <returns>실행할 슬롯이나, 열어 둔 원에서 누른 빈 슬롯. 고르지 않았거나 실행하면 안 되면 null.</returns>
    private async Task<QuickSlotTarget?> PickAsync(int virtualKey)
    {
        if (!_probes.IsCspActive())
        {
            return null;
        }

        var pressedAt = _now();
        _targets = ReadTargets();
        var start = _probes.GetCursor();
        try
        {
            var circle = _view.Open(_targets, ReadSets(), start);
            var openedAt = _now();
            _log.Write(Source, new { state = "open", openMs = ToMs(openedAt - pressedAt) });
            var (isOpen, picked, lastDownAt) = await HoldAsync(virtualKey, circle, start);
            if (!isOpen)
            {
                return null;
            }

            var releaseDelayMs = ToMs(_now() - lastDownAt);
            if (picked is { } number)
            {
                return Check(_targets[number - 1], releaseDelayMs);
            }

            if (_now() - openedAt > ToggleLimit)
            {
                _log.Write(Source, new { state = "cancel", releaseDelayMs });
                return null;
            }

            if (IsBlocked())
            {
                return null;
            }

            _log.Write(Source, new { state = "stay", releaseDelayMs });
            return await StayAsync(virtualKey, circle);
        }
        finally
        {
            _state = State.Closing;
            _view.Hide();
        }
    }

    /// <summary>키를 뗄 때까지 커서 쪽 조각을 강조한다.</summary>
    /// <returns>뗄 때까지 원이 열려 있었는지, 떼기 직전에 고른 조각(없으면 null), 마지막으로 눌려 있던 시각.</returns>
    private async Task<(bool IsOpen, int? Picked, TimeSpan LastDownAt)> HoldAsync(int virtualKey, QuickSlotCircle circle, (int X, int Y) start)
    {
        int? picked = null;
        var hasMoved = false;
        var lastDownAt = _now();
        while (_probes.IsKeyDown(virtualKey))
        {
            lastDownAt = _now();
            if (!_probes.IsCspActive())
            {
                LogSkip("CSP가 활성 창이 아님");
                await CloseUntilReleaseAsync(virtualKey);
                return (false, null, lastDownAt);
            }

            var cursor = _probes.GetCursor();
            hasMoved |= Math.Max(Math.Abs(cursor.X - start.X), Math.Abs(cursor.Y - start.Y)) >= StartDistance;
            picked = hasMoved && !_view.IsListOpen ? circle.PieceAt(cursor) : null;
            _view.Highlight(picked);
            await _delay(CheckInterval);
        }

        return (true, picked, lastDownAt);
    }

    /// <summary>키를 뗀 뒤 열어 둔 원에서 조각을 누르거나 닫힐 때까지 기다린다(FR-053).</summary>
    /// <returns>누른 조각의 슬롯. 연결이 비어 있을 수도 있다. 그냥 닫혔으면 null.</returns>
    private async Task<QuickSlotTarget?> StayAsync(int virtualKey, QuickSlotCircle circle)
    {
        (_press, _click, _closingKey) = (null, null, null);
        _state = State.Open;
        var wasButtonDown = _probes.IsMouseButtonDown();
        while (true)
        {
            await _delay(CheckInterval);
            if (_closingKey is { } reason)
            {
                LogClose(reason);
                await CloseUntilReleaseAsync(virtualKey);
                return null;
            }

            if (!_probes.IsCspActive())
            {
                LogClose("inactive");
                return null;
            }

            var cursor = _probes.GetCursor();
            var isInside = circle.Contains(cursor);
            var isButtonDown = _probes.IsMouseButtonDown();
            if (isButtonDown && !wasButtonDown && !isInside)
            {
                LogClose("outside");
                return null;
            }

            wasButtonDown = isButtonDown;
            if (_click is { } click && (!isButtonDown || _now() - click.At >= ButtonReleaseWait))
            {
                var target = Check(_targets[click.Number - 1], ToMs(_now() - click.At), allowsEmpty: true);
                LogClose(target?.Keys is null ? "cancel" : "run");
                return target;
            }

            _view.Highlight(isInside && !_view.IsListOpen ? circle.PieceAt(cursor) : null);
        }
    }

    /// <summary>원을 닫고 키를 뗄 때까지 기다려, 누르고 있는 키로 원이 다시 열리지 않게 한다.</summary>
    private async Task CloseUntilReleaseAsync(int virtualKey)
    {
        _state = State.Closing;
        _view.Hide();
        while (_probes.IsKeyDown(virtualKey))
        {
            await _delay(CheckInterval);
        }
    }

    /// <summary>세트를 바꾸고 열린 원의 조각을 새 세트의 연결로 바꾼다. CSP로는 아무것도 보내지 않는다(FR-054).</summary>
    private void SwitchSet(Action change)
    {
        if (_state is not (State.Held or State.Open))
        {
            return;
        }

        var before = _presets.ActiveName;
        change();
        // 세트가 그대로면 원을 연 뒤 설정 창에서 바꾼 연결을 반영하지 않는다(FR-040)
        if (_presets.ActiveName != before)
        {
            _targets = ReadTargets();
            _view.Show(_targets, ReadSets());
        }
    }

    private IReadOnlyList<QuickSlotTarget> ReadTargets() => [.. _slots.Slots.Select(QuickSlotTarget.Of)];

    private QuickSlotSets ReadSets() => new(_presets.Names, _presets.ActiveName);

    private void Release(int? number)
    {
        if (_press is { } press && press.Number == number && _now() - press.At < LongPress)
        {
            _click = (press.Number, _now());
        }

        _press = null;
    }

    /// <summary>고른 슬롯을 실행해도 되는지 확인하고 결과를 로그에 남긴다(FR-038).</summary>
    /// <param name="allowsEmpty">연결이 없는 슬롯도 돌려줄지.</param>
    /// <returns>실행하면 안 되면 null.</returns>
    private QuickSlotTarget? Check(QuickSlotTarget target, long releaseDelayMs, bool allowsEmpty = false)
    {
        if (IsBlocked(target.Number))
        {
            return null;
        }

        var isEmptyClick = allowsEmpty && target.IsEmpty;
        if (target.Keys is null && !isEmptyClick)
        {
            LogSkip(target.IsEmpty ? "연결이 비어 있음" : target.Problem, target.Number);
            return null;
        }

        _log.Write(Source, new { state = isEmptyClick ? "empty" : "pick", slot = target.Number, releaseDelayMs });
        return target;
    }

    /// <summary>지금 키를 보내면 안 되는 상태인지. 그러면 이유를 로그에 남긴다.</summary>
    private bool IsBlocked(int? slot = null)
    {
        if (!_probes.IsCspActive())
        {
            LogSkip("CSP가 활성 창이 아님", slot);
            return true;
        }

        if (ModifierKeys.Any(_probes.IsKeyDown))
        {
            LogSkip("수정키가 눌려 있음", slot);
            return true;
        }

        if (_probes.IsMouseButtonDown())
        {
            LogSkip("마우스 버튼이 눌려 있음", slot);
            return true;
        }

        return false;
    }

    private async Task RunAsync(QuickSlotTarget target)
    {
        if (target.Keys is not { } keys)
        {
            EmptyClicked?.Invoke(target.Number);
        }
        else if (await _send(keys, $"{Source}{target.Number}") == SendResult.Sent)
        {
            Sent?.Invoke(target.Number);
        }
    }

    private void LogClose(string reason) => _log.Write(Source, new { state = "close", reason });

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

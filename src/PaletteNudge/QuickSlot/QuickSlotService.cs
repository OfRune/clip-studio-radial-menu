using PaletteNudge.Logging;
using PaletteNudge.Presets;
using PaletteNudge.Relay;
using PaletteNudge.Slots;

namespace PaletteNudge.QuickSlot;

/// <summary>원을 그리는 창. 시험에서는 흉내 낸다.</summary>
internal interface IQuickSlotView
{
    /// <summary>원 위에서 펜이나 마우스 왼쪽 버튼을 눌렀다. 값은 조각 번호이고 가운데나 세트 줄이면 null.</summary>
    event Action<int?>? Pressed;

    /// <summary>원 위에서 누른 것을 뗐다. 원 밖에서 떼도 알린다.</summary>
    event Action? Released;

    /// <summary>떼기 전에 Windows가 누름을 끊었다.</summary>
    event Action? PressLost;

    /// <summary>색 영역을 눌러 색을 고르기 시작했다(FR-050).</summary>
    event Action? ColorPressed;

    /// <summary>색 영역에서 뗐다. 값은 고른 색이 있는 화면 좌표(물리 픽셀)다.</summary>
    event Action<(int X, int Y)>? ColorPicked;

    /// <summary>커서를 가운데에 두고 원을 보인다.</summary>
    /// <returns>화면에 놓인 원의 위치.</returns>
    QuickSlotCircle Open(IReadOnlyList<QuickSlotTarget> targets, string setName, (int X, int Y) cursor);

    /// <summary>열린 원의 조각과 세트 이름을 바꾼다.</summary>
    void Show(IReadOnlyList<QuickSlotTarget> targets, string setName);

    void Highlight(int? number);

    /// <summary>끌고 있는 조각을 원래 자리에서 움직인 만큼(물리 픽셀) 옮겨 보인다(FR-051). 끌기가 끝나면 번호는 null이다.</summary>
    void ShowDrag(int? number, (int X, int Y) moved);

    /// <summary>
    /// 색 영역의 위치 표시를 보이고 누름을 받을지. CSP가 화면의 색을 가져가는 동안에는 표시가 색에 섞이지 않게 지우고,
    /// 앱이 보낸 클릭을 새로 누른 것으로 받지 않는다. 화면에 그린 뒤 돌아온다.
    /// </summary>
    void SetColorReady(bool isReady);

    /// <summary>색을 보내지 못한 이유를 보인다. 다시 누르거나 원을 새로 열면 사라진다.</summary>
    void ShowColorProblem(string text);

    void Hide();
}

/// <summary>원형 퀵슬롯이 Windows에 묻는 것. 물을 때의 상태만 보고 저장하지 않는다(key-relay FR-007의 예외).</summary>
internal sealed record QuickSlotProbes(
    Func<bool> IsCspActive, Func<int, bool> IsKeyDown, Func<bool> IsMouseButtonDown, Func<(int X, int Y)> GetCursor)
{
    // Shift, Ctrl, Alt, 왼쪽 Win, 오른쪽 Win
    private static readonly int[] ModifierKeys = [0x10, 0x11, 0x12, 0x5B, 0x5C];

    public bool IsModifierDown => ModifierKeys.Any(IsKeyDown);
}

/// <summary>
/// 세트 키를 누르고 있는 동안 그 세트의 원을 보이고, 떼면 커서 쪽 조각의 슬롯을 실행한다(ui-ux FR-037~040).
/// 가운데에서 짧게 눌렀다 떼면 원을 열어 두고, 조각을 누르면 실행한다(FR-053).
/// 열어 둔 원은 다른 세트 키를 누르면 그 세트로 바뀌고, 조각을 끌면 두 슬롯의 연결을 맞바꾼다(FR-051).
/// </summary>
internal sealed class QuickSlotService
{
    /// <summary>키를 뗐는지와 커서 위치를 확인하는 간격. 원이 열려 있는 동안에만 확인한다.</summary>
    public static readonly TimeSpan CheckInterval = TimeSpan.FromMilliseconds(15);

    /// <summary>
    /// 커서가 이만큼(물리 픽셀) 움직이기 전에는 조각을 고르지 않는다. 화면 가장자리에서는 원이 안쪽으로 밀려
    /// 커서가 처음부터 조각 위에 있으므로, 키를 눌렀다 떼기만 해도 슬롯이 실행되는 것을 막는다.
    /// </summary>
    public const int StartDistance = 8;

    /// <summary>조각을 고르지 않고 이 시간 안에 키를 떼면 원을 열어 둔다(FR-053).</summary>
    public static readonly TimeSpan ToggleLimit = TimeSpan.FromSeconds(0.3);

    /// <summary>
    /// 조각을 누른 지점에서 이만큼 움직이면 끌기가 된다(FR-051). 화면 배율을 적용하기 전 픽셀이다.
    /// 누를 때 펜이 조금 흔들리는 것은 끌기로 보지 않는다.
    /// </summary>
    public const double DragDistance = 10;

    /// <summary>펜을 뗀 것이 버튼 상태에 늦게 나타날 수 있어, 조각을 누르고 뗀 뒤 버튼이 풀리기를 기다리는 시간.</summary>
    public static readonly TimeSpan ButtonReleaseWait = TimeSpan.FromSeconds(0.1);

    private const string Source = "quickSlot";

    private readonly PresetListViewModel _presets;
    private readonly HotkeyService _hotkeys;
    private readonly IQuickSlotView _view;
    private readonly QuickSlotProbes _probes;
    private readonly ColorPickService _colors;
    private readonly Func<KeySequence, string, Task<SendResult>> _send;
    private readonly ILog _log;
    private readonly Func<TimeSpan> _now;
    private readonly Func<TimeSpan, Task> _delay;
    private State _state;

    /// <summary>등록을 맡긴 세트 키들의 번호. 지운 세트의 키를 푸는 데 쓴다.</summary>
    private readonly HashSet<int> _ids = [];

    /// <summary>원이 보이는 세트. 닫혀 있으면 마지막 세트다.</summary>
    private PresetRow? _set;

    /// <summary>보이는 세트의 원을 열거나 그 세트로 바꾼 키.</summary>
    private int _key;

    /// <summary>열어 둔 원에서 다른 세트 키로 세트를 바꾼 적이 있는지.</summary>
    private bool _hasSwitched;

    /// <summary>열린 원의 조각들. 원에서 세트를 바꾸거나 순서를 바꿀 때만 바뀐다(FR-040).</summary>
    private IReadOnlyList<QuickSlotTarget> _targets = [];

    /// <summary>화면에 놓인 원. 닫혀 있으면 마지막 위치다.</summary>
    private QuickSlotCircle _circle = new(0, 0, 0, 0);

    /// <summary>누르고 있는 조각과 누른 지점.</summary>
    private (int Number, (int X, int Y) At)? _press;

    /// <summary>누르고 있는 조각을 끌고 있는지.</summary>
    private bool _isDragging;

    /// <summary>색 영역을 누르고 있는지.</summary>
    private bool _isColoring;

    /// <summary>열어 둔 원에서 끌지 않고 눌렀다 뗀 조각과 뗀 시각.</summary>
    private (int Number, TimeSpan At)? _click;

    /// <summary>열어 둔 원을 닫게 한 키. 로그에 남길 이유(again, slotKey)이고 없으면 null.</summary>
    private string? _closingKey;

    /// <param name="send">키 순서를 보낸다. 두 번째 값은 로그에 남길 요청한 곳이다.</param>
    /// <param name="now">지금 시각. 앱이 켜진 뒤 흐른 시간이면 된다.</param>
    public QuickSlotService(
        PresetListViewModel presets,
        HotkeyService hotkeys,
        IQuickSlotView view,
        QuickSlotProbes probes,
        ColorPickService colors,
        Func<KeySequence, string, Task<SendResult>> send,
        ILog log,
        Func<TimeSpan> now,
        Func<TimeSpan, Task> delay)
    {
        (_presets, _colors) = (presets, colors);
        (_hotkeys, _view, _probes, _send, _log, _now, _delay) = (hotkeys, view, probes, send, log, now, delay);
        hotkeys.RegistrationTried += ShowRegistration;
        hotkeys.Pressed += async id => await ReceiveAsync(id);
        presets.Changed += (_, _) => UpdateKeys();
        view.Pressed += number => _press = IsOpen && number is { } piece ? (piece, _probes.GetCursor()) : null;
        view.Released += Release;
        view.PressLost += EndPress;
        view.ColorPressed += () => _isColoring = IsOpen;
        view.ColorPicked += async point => await PickColorAsync(point);
        UpdateKeys();
    }

    private enum State
    {
        Closed,

        /// <summary>세트 키를 누르고 있어 원이 열려 있다.</summary>
        Held,

        /// <summary>키를 뗐지만 원을 열어 두었다.</summary>
        Open,

        /// <summary>원을 닫고 고른 슬롯을 실행하거나 키를 떼기를 기다린다.</summary>
        Closing,
    }

    /// <summary>열어 둔 원에서 연결이 없는 조각을 눌렀다. 값은 원의 세트와 슬롯 번호이고, 원은 이미 닫혔다(FR-053).</summary>
    public event Action<PresetRow, int>? EmptyClicked;

    private bool IsOpen => _state is State.Held or State.Open;

    internal async Task ReceiveAsync(int id)
    {
        var set = _presets.Presets.FirstOrDefault(row => IdOf(row) == id);
        if (_state == State.Open)
        {
            if (set is null || set == _set)
            {
                // 바로 실행 키는 SlotKeyReceiver가 평소처럼 실행한다
                _closingKey = set is null ? "directKey" : "again";
            }
            else
            {
                SwitchTo(set);
            }

            return;
        }

        if (_state == State.Held && set is not null && set != _set)
        {
            LogSkip("다른 세트 키를 누르고 있음");
        }

        // 누르고 있는 동안의 자동 반복은 새로 누른 것이 아니다
        if (_state != State.Closed || set?.VirtualKey is not { } virtualKey)
        {
            return;
        }

        (_state, _set, _key, _hasSwitched) = (State.Held, set, virtualKey, false);
        try
        {
            if (await PickAsync(set, virtualKey) is { } target)
            {
                await RunAsync(target);
            }

            if (_hasSwitched)
            {
                // 세트를 바꾼 키를 아직 누르고 있으면, 앱이 키를 보낸 뒤 이어지는 반복 신호를 Windows가 새로 누른 것으로 본다
                await WaitForReleaseAsync();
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
    private async Task<QuickSlotTarget?> PickAsync(PresetRow set, int virtualKey)
    {
        if (!_probes.IsCspActive())
        {
            return null;
        }

        var pressedAt = _now();
        _targets = ReadTargets(set);
        var start = _probes.GetCursor();
        try
        {
            _circle = _view.Open(_targets, set.Name, start);
            var openedAt = _now();
            _log.Write(Source, new { state = "open", preset = set.Name, openMs = ToMs(openedAt - pressedAt) });
            var (isOpen, picked, lastDownAt) = await HoldAsync(virtualKey, start);
            if (!isOpen)
            {
                return null;
            }

            var releaseDelayMs = ToMs(_now() - lastDownAt);
            if (_isDragging || _isColoring)
            {
                // 끄는 도중 키를 떼면 순서도 바꾸지 않고 실행하지도 않으며, 고르던 색도 버린다(FR-051, FR-053)
                _log.Write(Source, new { state = "cancel", releaseDelayMs });
                return null;
            }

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
            return await StayAsync();
        }
        finally
        {
            Close();
        }
    }

    /// <summary>키를 뗄 때까지 커서 쪽 조각을 강조한다.</summary>
    /// <returns>뗄 때까지 원이 열려 있었는지, 떼기 직전에 고른 조각(없으면 null), 마지막으로 눌려 있던 시각.</returns>
    private async Task<(bool IsOpen, int? Picked, TimeSpan LastDownAt)> HoldAsync(int virtualKey, (int X, int Y) start)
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
                await CloseUntilReleaseAsync();
                return (false, null, lastDownAt);
            }

            var cursor = _probes.GetCursor();
            hasMoved |= Math.Max(Math.Abs(cursor.X - start.X), Math.Abs(cursor.Y - start.Y)) >= StartDistance;
            var isDragging = UpdateDrag(cursor);
            picked = hasMoved && !isDragging && !_isColoring ? _circle.PieceAt(cursor) : null;
            _view.Highlight(isDragging ? PieceInside(cursor) : picked);
            await _delay(CheckInterval);
        }

        return (true, picked, lastDownAt);
    }

    /// <summary>키를 뗀 뒤 열어 둔 원에서 조각을 누르거나 닫힐 때까지 기다린다(FR-053).</summary>
    /// <returns>누른 조각의 슬롯. 연결이 비어 있을 수도 있다. 그냥 닫혔으면 null.</returns>
    private async Task<QuickSlotTarget?> StayAsync()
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
                await CloseUntilReleaseAsync();
                return null;
            }

            if (!_probes.IsCspActive())
            {
                LogClose("inactive");
                return null;
            }

            var cursor = _probes.GetCursor();
            var isButtonDown = _probes.IsMouseButtonDown();
            // 조각을 누른 것이 버튼 상태에 늦게 나타나도, 그 사이 밖으로 끈 것을 바깥 누름으로 보지 않는다
            if (isButtonDown && !wasButtonDown && !_circle.Contains(cursor) && _press is null && !_isColoring)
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

            UpdateDrag(cursor);
            _view.Highlight(_isColoring ? null : PieceInside(cursor));
        }
    }

    /// <summary>원을 닫는다. 끌던 것이 있으면 취소한다.</summary>
    private void Close()
    {
        _state = State.Closing;
        EndPress();
        _view.Hide();
    }

    /// <summary>원을 닫고 키를 뗄 때까지 기다려, 누르고 있는 키로 원이 다시 열리지 않게 한다.</summary>
    private async Task CloseUntilReleaseAsync()
    {
        Close();
        await WaitForReleaseAsync();
    }

    private async Task WaitForReleaseAsync()
    {
        while (_probes.IsKeyDown(_key))
        {
            await _delay(CheckInterval);
        }
    }

    /// <summary>열어 둔 원을 그 자리에서 다른 세트로 바꾼다. 조각의 연결은 이 순간의 것을 읽는다(FR-040, FR-053).</summary>
    private void SwitchTo(PresetRow set)
    {
        // 끄는 도중이나 누른 조각을 실행하기 직전에 바꾸면 다른 세트의 조각이 바뀌거나 실행된다
        if (_isDragging || _click is not null || set.VirtualKey is not { } virtualKey)
        {
            LogSkip("원의 조각을 쓰고 있음");
            return;
        }

        _press = null;
        (_set, _key, _hasSwitched) = (set, virtualKey, true);
        _targets = ReadTargets(set);
        _view.Show(_targets, set.Name);
        _log.Write(Source, new { state = "switch", preset = set.Name });
    }

    private IReadOnlyList<QuickSlotTarget> ReadTargets(PresetRow set) => [.. _presets.SlotsOf(set).Select(QuickSlotTarget.Of)];

    /// <summary>원 안에서 커서가 있는 조각. 가운데나 원 밖이면 null.</summary>
    private int? PieceInside((int X, int Y) cursor) => _circle.Contains(cursor) ? _circle.PieceAt(cursor) : null;

    /// <summary>누른 지점에서 충분히 움직였으면 끌기를 시작하고, 끄는 조각을 움직인 만큼 옮겨 보인다(FR-051).</summary>
    /// <returns>끌고 있는지.</returns>
    private bool UpdateDrag((int X, int Y) cursor)
    {
        if (_press is not { } press)
        {
            return false;
        }

        var moved = (X: cursor.X - press.At.X, Y: cursor.Y - press.At.Y);
        var scale = _circle.OuterRadius / QuickSlotLayout.OuterRadius;
        _isDragging |= Math.Sqrt(Math.Pow(moved.X, 2) + Math.Pow(moved.Y, 2)) >= DragDistance * scale;
        if (_isDragging)
        {
            _view.ShowDrag(press.Number, moved);
        }

        return _isDragging;
    }

    private void Release()
    {
        var cursor = _probes.GetCursor();
        // 확인 간격보다 빨리 끌어 놓은 것도 끌기로 본다
        var isDragged = UpdateDrag(cursor);
        var (press, number) = (_press, PieceInside(cursor));
        EndPress();
        if (press is not { } pressed)
        {
            return;
        }

        if (isDragged)
        {
            if (number is { } to && to != pressed.Number)
            {
                Swap(pressed.Number, to);
            }
        }
        else if (_state == State.Open && pressed.Number == number)
        {
            _click = (pressed.Number, _now());
        }
    }

    private void EndPress()
    {
        if (_isDragging)
        {
            _view.ShowDrag(null, default);
        }

        (_press, _isDragging, _isColoring) = (null, false, false);
    }

    /// <summary>고른 자리의 색을 CSP의 그리기색으로 만든다. 원은 닫지 않는다(FR-050).</summary>
    private async Task PickColorAsync((int X, int Y) point)
    {
        // 색을 보내는 도중 원을 닫았다 다시 열면 다른 원이다
        var circle = _circle;
        bool IsSameOpen() => IsOpen && _closingKey is null && ReferenceEquals(circle, _circle);
        if (!_isColoring)
        {
            return;
        }

        _isColoring = false;
        try
        {
            _view.SetColorReady(false);
            var problem = await _colors.PickAsync(point, IsSameOpen);
            if (problem != "" && IsSameOpen())
            {
                _view.ShowColorProblem(problem);
            }

            // 앱이 보낸 클릭이 원 창에 올 때까지 색 영역이 누름을 받지 않게 한다
            await _delay(ColorPickService.ClickDelay);
        }
        catch (Exception e)
        {
            // 한 번 실패했다고 앱이 꺼지면 안 된다
            _log.WriteError(nameof(ColorPickService), e);
        }
        finally
        {
            _view.SetColorReady(true);
        }
    }

    /// <summary>원이 보이는 세트에서 두 슬롯의 연결을 맞바꾸고 원의 조각도 바꾼다. 나머지 조각은 원을 연 때 그대로 둔다(FR-040, FR-051).</summary>
    private void Swap(int from, int to)
    {
        _presets.Swap(_set!, from, to);
        var (first, second) = (_targets[from - 1], _targets[to - 1]);
        _targets = [.. _targets.Select(target =>
            target.Number == from ? second with { Number = from } : target.Number == to ? first with { Number = to } : target)];
        _view.Show(_targets, _set!.Name);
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

        if (_probes.IsModifierDown)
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
            EmptyClicked?.Invoke(_set!, target.Number);
        }
        else
        {
            await _send(keys, $"{Source}{target.Number}");
        }
    }

    private void LogClose(string reason) => _log.Write(Source, new { state = "close", reason });

    private void LogSkip(string reason, int? slot = null) => _log.Write("skip", new { source = $"{Source}{slot}", reason });

    private static long ToMs(TimeSpan time) => (long)Math.Round(time.TotalMilliseconds);

    /// <summary>세트 키의 등록 번호. 바로 실행 키가 쓰는 1~8 다음부터다.</summary>
    internal static int IdOf(PresetRow set) => SlotListViewModel.SlotCount + set.Number;

    private void UpdateKeys()
    {
        foreach (var id in _ids.Except(_presets.Presets.Select(IdOf)).ToList())
        {
            _hotkeys.SetKey(id, null);
            _ids.Remove(id);
        }

        foreach (var set in _presets.Presets)
        {
            _hotkeys.SetKey(IdOf(set), set.VirtualKey);
            _ids.Add(IdOf(set));
        }
    }

    private void ShowRegistration(int id, int? errorCode)
    {
        if (_presets.Presets.FirstOrDefault(row => IdOf(row) == id) is not { } set)
        {
            return;
        }

        if (errorCode is not null && !set.IsKeyTaken)
        {
            // CSP로 돌아올 때마다 다시 시도하므로, 이어지는 실패는 한 번만 남긴다
            _log.Write("error", new { call = "RegisterHotKey", code = errorCode, source = Source, preset = set.Name });
        }

        set.IsKeyTaken = errorCode is not null;
    }
}

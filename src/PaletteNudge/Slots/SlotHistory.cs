namespace PaletteNudge.Slots;

/// <summary>
/// 연결 변경을 되돌리기 위한 기록(ui-ux FR-042). 한 번의 조작을 한 단계로 쌓고, 단계마다 바뀐 칸의 앞 연결만 둔다.
/// 바뀌지 않은 칸은 두지 않아야 그 사이에 고친 표시 이름이 되돌리기로 사라지지 않는다.
/// </summary>
internal sealed class SlotHistory
{
    public const int MaxSteps = 20;

    private readonly List<IReadOnlyList<(SlotRow Slot, SlotLink? Link)>> _steps = [];

    public bool IsEmpty => _steps.Count == 0;

    /// <summary>한 단계를 쌓는다. 가득 찼으면 가장 오래된 단계를 버린다.</summary>
    public void Push(IReadOnlyList<(SlotRow Slot, SlotLink? Link)> before)
    {
        _steps.Add(before);
        if (_steps.Count > MaxSteps)
        {
            _steps.RemoveAt(0);
        }
    }

    /// <summary>마지막 단계를 꺼낸다. 비어 있으면 빈 목록.</summary>
    public IReadOnlyList<(SlotRow Slot, SlotLink? Link)> Pop()
    {
        if (IsEmpty)
        {
            return [];
        }

        var last = _steps[^1];
        _steps.RemoveAt(_steps.Count - 1);
        return last;
    }

    public void Clear() => _steps.Clear();
}

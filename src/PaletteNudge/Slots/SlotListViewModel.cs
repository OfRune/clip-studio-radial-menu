using PaletteNudge.Settings;

namespace PaletteNudge.Slots;

/// <summary>슬롯 5개의 상태. 슬롯 키는 서로 겹칠 수 없다.</summary>
internal sealed class SlotListViewModel
{
    public const int SlotCount = 5;

    public SlotListViewModel(IReadOnlyList<SlotSettings?> saved)
    {
        var rows = new List<SlotRow>();
        for (var number = 1; number <= SlotCount; number++)
        {
            // 설정 파일을 직접 고쳐 빈 항목, 쓸 수 없는 키, 겹치는 키가 들어 있을 수 있다. 그런 슬롯은 비워 둔다
            var key = saved.FirstOrDefault(slot => slot?.No == number)?.Key?.Vk;
            var isUsable = key is { } value && SlotKeyRules.FindProblem(value) is null && rows.All(row => row.VirtualKey != value);
            rows.Add(new SlotRow(number, isUsable ? key : null, FindProblem));
        }

        Slots = rows;
        foreach (var row in rows)
        {
            row.KeyChanged += (_, _) => Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>저장할 값이 바뀌었다.</summary>
    public event EventHandler? Changed;

    public IReadOnlyList<SlotRow> Slots { get; }

    public IReadOnlyList<SlotSettings> ToSettings() =>
    [
        .. Slots.Select(slot => new SlotSettings
        {
            No = slot.Number,
            Key = slot.VirtualKey is { } key ? new SlotKeySettings { Vk = key, Name = SlotKeyRules.NameOf(key) } : null,
        }),
    ];

    private string? FindProblem(SlotRow slot, int virtualKey) =>
        SlotKeyRules.FindProblem(virtualKey)
        ?? (Slots.FirstOrDefault(other => other != slot && other.VirtualKey == virtualKey) is { } used
            ? $"{SlotKeyRules.NameOf(virtualKey)}은(는) {used.Title}에서 쓰고 있습니다"
            : null);
}

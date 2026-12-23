using PaletteNudge.Settings;
using PaletteNudge.Slots;
using PaletteNudge.Strings;

namespace PaletteNudge.Presets;

/// <summary>
/// 시작할 때 세트(프리셋) 목록과 지금 슬롯 연결을 맞춘다(preset FR-011, main-app 설계 4.7절).
/// 어느 세트와도 다른 연결은 새 세트로 옮긴다. 끝나면 세트가 하나 이상이고 지금 세트의 연결이 슬롯 연결과 같다.
/// </summary>
internal static class PresetStart
{
    /// <summary>읽을 때 남길 세트 수. 20개일 때 옮긴 "이전 연결" 하나를 더 남긴다(D31, 사용자 결정 2026-12-23).</summary>
    private const int MaxReadCount = PresetListViewModel.MaxCount + 1;

    /// <returns>바뀐 설정. 맞출 것이 없으면 받은 설정 그대로.</returns>
    public static AppSettings Apply(AppSettings settings)
    {
        // 설정 파일을 직접 고쳐 이름이 겹치거나 비었거나 너무 많을 수 있다. 앞의 것만 쓴다
        List<PresetSettings> presets =
        [
            .. settings.Presets.Where(preset => PresetListViewModel.IsValidName(preset.Name)).DistinctBy(preset => preset.Name.Trim()).Take(MaxReadCount),
        ];
        if (presets.Count == 0)
        {
            presets.Add(new PresetSettings { Name = PresetListViewModel.NewName(presets) });
        }

        var active = presets.Find(preset => preset.Name == settings.ActivePreset) ?? presets[0];
        var slots = settings.Slots;
        if (slots.All(slot => slot?.Link is null))
        {
            slots = active.Slots.All(slot => slot?.Link is null) ? slots : WithLinks(slots, active.Slots);
        }
        else if (!Matches(active, slots))
        {
            if (presets.Find(preset => Matches(preset, slots)) is { } same)
            {
                active = same;
            }
            else if (presets.Count < MaxReadCount)
            {
                active = new PresetSettings { Name = PreviousName(presets), Slots = WithLinks([], slots) };
                presets.Add(active);
            }
            else
            {
                // 더 옮길 자리가 없다. 이름을 붙여 저장한 세트를 지키고 슬롯을 지금 세트에 맞춘다
                slots = WithLinks(slots, active.Slots);
            }
        }

        return ReferenceEquals(slots, settings.Slots) && active.Name == settings.ActivePreset && presets.SequenceEqual(settings.Presets)
            ? settings
            : settings with { Slots = slots, Presets = presets, ActivePreset = active.Name };
    }

    private static string PreviousName(IReadOnlyList<PresetSettings> presets)
    {
        var name = Ui.Get("preset.previous");
        return PresetListViewModel.IsTaken(presets, name)
            ? PresetListViewModel.FirstFree(presets, 2, number => Ui.Format("preset.previousNumbered", number))
            : name;
    }

    /// <summary>슬롯 키는 그대로 두고 연결만 바꾼 슬롯 8개.</summary>
    private static List<SlotSettings> WithLinks(IReadOnlyList<SlotSettings?> keys, IReadOnlyList<SlotSettings?> links) =>
    [
        .. Enumerable.Range(1, SlotListViewModel.SlotCount)
            .Select(number => new SlotSettings { No = number, Key = Find(keys, number)?.Key, Link = Find(links, number)?.Link }),
    ];

    /// <summary>슬롯 연결이 이 세트와 같은지. CSP에서 따라 바뀌는 서브툴 이름은 보지 않는다.</summary>
    private static bool Matches(PresetSettings preset, IReadOnlyList<SlotSettings?> slots) =>
        Enumerable.Range(1, SlotListViewModel.SlotCount).All(number => WithoutName(preset.Slots, number) == WithoutName(slots, number));

    private static SlotLinkSettings? WithoutName(IReadOnlyList<SlotSettings?> slots, int number) =>
        Find(slots, number)?.Link is { } link ? link with { SubtoolName = "" } : null;

    private static SlotSettings? Find(IReadOnlyList<SlotSettings?> slots, int number) => slots.FirstOrDefault(slot => slot?.No == number);
}

using PaletteNudge.Features;
using PaletteNudge.Settings;
using PaletteNudge.Slots;
using PaletteNudge.Strings;

namespace PaletteNudge.Presets;

/// <summary>
/// 처음 실행할 때 프리셋 목록에 넣는 작업 단계별 프리셋 3개(main-app 설계 8.3절 D13, 묶음은 사용자 결정 2026-12-22).
/// 슬롯 연결은 바꾸지 않고 목록에만 넣는다. 사용자가 지우면 다시 넣지 않는다.
/// </summary>
internal static class PresetDefaults
{
    /// <summary>프리셋 이름과 슬롯 1~8에 연결할 기능 ID.</summary>
    public static IReadOnlyList<(string Name, string[] FeatureIds)> Presets { get; } =
    [
        (Ui.Get("preset.default.sketch"), ["F0292", "F0293", "F0298", "F0296", "F0482", "F0483", "F0535", "F0537"]),
        (Ui.Get("preset.default.lineColor"), ["F0325", "F0185", "F0237", "F0272", "F0274", "F0061", "F0493", "F0494"]),
        (Ui.Get("preset.default.finish"), ["F0261", "F0262", "F0079", "F0090", "F0298", "F0296", "F0272", "F0274"]),
    ];

    /// <summary>
    /// 아직 넣지 않았으면 한 번만 넣는다. 같은 이름의 프리셋이 이미 있으면 그 프리셋은 건너뛰고, 20개를 넘기지 않는다.
    /// 기능 DB에 없는 기능의 슬롯은 비워 둔다.
    /// </summary>
    /// <returns>바뀐 설정. 넣을 것이 없으면 받은 설정 그대로.</returns>
    public static AppSettings Apply(AppSettings settings, FeatureDb db)
    {
        if (settings.PresetDefaultsApplied)
        {
            return settings;
        }

        var presets = settings.Presets.ToList();
        foreach (var (name, ids) in Presets)
        {
            if (presets.Count >= PresetListViewModel.MaxCount || presets.Any(preset => preset.Name.Trim() == name))
            {
                continue;
            }

            presets.Add(new PresetSettings
            {
                Name = name,
                Slots = [.. ids.Select((id, index) => new SlotSettings { No = index + 1, Link = db.Find(id) is { } item ? LinkOf(item) : null })],
            });
        }

        return settings with { Presets = presets, PresetDefaultsApplied = true };
    }

    private static SlotLinkSettings LinkOf(FeatureItem item) => new()
    {
        Type = SlotLinkSettings.FeatureType,
        FeatureId = item.Id,
        Label = SlotLink.CreateFeature(item.Id, item.Name).Label,
        SubtoolName = item.Name,
    };
}

using PaletteNudge.Settings;

namespace PaletteNudge.Presets;

/// <summary>시작할 때 읽은 세트(프리셋) 목록을 정리한다(preset FR-011). 끝나면 세트가 하나 이상이다.</summary>
internal static class PresetStart
{
    /// <returns>바뀐 설정. 정리할 것이 없으면 받은 설정 그대로.</returns>
    public static AppSettings Apply(AppSettings settings)
    {
        // 설정 파일을 직접 고쳐 이름이 겹치거나 비었거나 너무 많을 수 있다. 앞의 것만 쓴다
        List<PresetSettings> presets =
        [
            .. settings.Presets.Where(preset => PresetListViewModel.IsValidName(preset.Name)).DistinctBy(preset => preset.Name.Trim()).Take(PresetListViewModel.MaxCount),
        ];
        if (presets.Count == 0)
        {
            presets.Add(new PresetSettings { Name = PresetListViewModel.NewName(presets) });
        }

        return presets.SequenceEqual(settings.Presets) ? settings : settings with { Presets = presets };
    }
}

using PaletteNudge.Settings;

namespace PaletteNudge.Slots;

/// <summary>처음 실행할 때 슬롯 1~5에 넣는 기본 슬롯 키 F5~F9(FR-001). CSP 단축키와 겹쳐도 넣고, 겹침은 슬롯 줄에서 알린다(FR-002).</summary>
internal static class SlotKeyDefaults
{
    /// <summary>슬롯 1~5의 기본 키(F5~F9의 가상 키 코드).</summary>
    public static IReadOnlyList<int> Keys { get; } = [0x74, 0x75, 0x76, 0x77, 0x78];

    /// <summary>
    /// 아직 판단하지 않았으면 한 번만 판단한다. 저장된 슬롯 키가 하나도 없을 때만 기본 키를 넣고,
    /// 이미 슬롯 키가 있으면 그대로 둔다. 어느 쪽이든 판단했다고 표시해 다음 실행에서 다시 넣지 않는다.
    /// </summary>
    /// <returns>바뀐 설정. 판단할 것이 없으면 받은 설정 그대로.</returns>
    public static AppSettings Apply(AppSettings settings)
    {
        if (settings.SlotKeyDefaultsApplied)
        {
            return settings;
        }

        // 설정 파일을 직접 고쳐 빈 항목이 있을 수 있다
        var hasKey = settings.Slots.Any(slot => slot?.Key is not null);
        var slots = hasKey
            ? settings.Slots
            :
            [
                .. Keys.Select((key, index) =>
                    (settings.Slots.FirstOrDefault(slot => slot?.No == index + 1) ?? new SlotSettings { No = index + 1 }) with
                    {
                        Key = new SlotKeySettings { Vk = key, Name = SlotKeyRules.NameOf(key) },
                    }),
            ];
        return settings with { Slots = slots, SlotKeyDefaultsApplied = true };
    }
}

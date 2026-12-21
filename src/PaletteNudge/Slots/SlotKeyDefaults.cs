using PaletteNudge.Settings;

namespace PaletteNudge.Slots;

/// <summary>처음 실행할 때 슬롯 1~8에 넣는 기본 슬롯 키 F1~F8(FR-001). CSP 단축키와 겹쳐도 넣고, 겹침은 슬롯 줄에서 알린다(FR-002).
/// F1~F4는 CSP 기본 단축키(도움말, 잘라내기, 복사, 붙여넣기)와 겹친다. 잘라내기·복사·붙여넣기는 Ctrl 조합이 따로 있다.</summary>
internal static class SlotKeyDefaults
{
    /// <summary>슬롯 1~8의 기본 키(F1~F8의 가상 키 코드).</summary>
    public static IReadOnlyList<int> Keys { get; } = [0x70, 0x71, 0x72, 0x73, 0x74, 0x75, 0x76, 0x77];

    /// <summary>
    /// 아직 판단하지 않았으면 한 번만 판단한다. 슬롯 1~8에 저장된 슬롯 키가 하나도 없을 때만 기본 키를 넣고,
    /// 이미 슬롯 키가 있으면 그대로 둔다. 어느 쪽이든 판단했다고 표시해 다음 실행에서 다시 넣지 않는다.
    /// 슬롯 목록은 1~8 하나씩으로 정리한다. 앱이 읽지 않는 범위 밖 번호와 겹친 번호의 뒤 항목은 버린다.
    /// </summary>
    /// <returns>바뀐 설정. 판단할 것이 없으면 받은 설정 그대로.</returns>
    public static AppSettings Apply(AppSettings settings)
    {
        if (settings.SlotKeyDefaultsApplied)
        {
            return settings;
        }

        // 설정 파일을 직접 고쳐 빈 항목, 범위 밖 번호, 겹친 번호가 있을 수 있다. 앱이 읽는 것처럼 번호마다 첫 항목을 쓴다
        var slots = Keys
            .Select((_, index) => settings.Slots.FirstOrDefault(slot => slot?.No == index + 1) ?? new SlotSettings { No = index + 1 })
            .ToList();
        if (slots.All(slot => slot.Key is null))
        {
            slots = [.. slots.Select((slot, index) => slot with { Key = new SlotKeySettings { Vk = Keys[index], Name = SlotKeyRules.NameOf(Keys[index]) } })];
        }

        return settings with { Slots = slots, SlotKeyDefaultsApplied = true };
    }
}

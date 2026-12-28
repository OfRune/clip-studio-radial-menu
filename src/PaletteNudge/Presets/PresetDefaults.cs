using PaletteNudge.Features;
using PaletteNudge.Settings;
using PaletteNudge.Slots;
using PaletteNudge.Strings;

namespace PaletteNudge.Presets;

/// <summary>처음 상태로 시작할 때 넣는 기본 세트 2개(preset FR-061). 정상으로 읽은 설정 파일에는 넣지 않으므로 사용자가 지운 세트는 되살아나지 않는다.</summary>
internal static class PresetDefaults
{
    private const int F1 = 0x70;
    private const int F2 = 0x71;

    /// <summary>
    /// F1 "그리기"는 CSP 기본 서브툴, F2 "편집"은 올가미 선택과 기능이다. 서브툴의 고유 ID는 설치할 때마다 같다(5.2.2에서 확인).
    /// 기능 DB에 없는 기능의 슬롯은 비워 둔다.
    /// </summary>
    public static IReadOnlyList<PresetSettings> Create(FeatureDb db) =>
    [
        Set(
            Ui.Get("preset.default.draw"),
            F1,
            [
                SubTool("2E9538829638428087045198CA1DE791", Ui.Get("preset.default.gPen")),
                SubTool("913B9EFBB4204EDCB6F60468664D5B0D", Ui.Get("preset.default.pencil")),
                SubTool("2B978732200740F4948570566A18C286", Ui.Get("preset.default.eraserName"), Ui.Get("preset.default.eraser")),
                SubTool("755C7DFE595C4A5F98ABC35968D60C40", Ui.Get("preset.default.fillName"), Ui.Get("preset.default.fill")),
                SubTool("CFA345E18BAE4CAF887FE57EDF807D6B", Ui.Get("preset.default.enclose")),
                SubTool("15DF1143AA894D5FA9DAAD9C74D9D011", Ui.Get("preset.default.watercolor")),
                SubTool("D354F06355974E9FB26C281A69CD1518", Ui.Get("preset.default.airbrushName"), Ui.Get("preset.default.airbrush")),
                SubTool("FC2C07600C534E8B9FCE414914CE7153", Ui.Get("preset.default.blend")),
            ]),
        Set(
            Ui.Get("preset.default.edit"),
            F2,
            [
                SubTool("F6020CCD0BD748F69D36E0665032B798", Ui.Get("preset.default.lasso")),
                .. new[] { "F0272", "F0274", "F0087", "F0090", "F0237", "F0079", "F0298" }.Select(id => db.Find(id) is { } item ? Feature(item) : null),
            ]),
    ];

    private static PresetSettings Set(string name, int key, IReadOnlyList<SlotLinkSettings?> links) => new()
    {
        Name = name,
        Key = new SlotKeySettings { Vk = key, Name = SlotKeyRules.NameOf(key) },
        Slots = [.. links.Select((link, index) => new SlotSettings { No = index + 1, Link = link })],
    };

    /// <summary>표시 이름이 CSP의 이름과 같으면 CSP에서 바뀐 이름을 따라간다. CSP의 이름만으로 도구를 알기 어려우면 표시 이름을 따로 준다.</summary>
    private static SlotLinkSettings SubTool(string uuid, string name, string? label = null) =>
        new() { Type = SlotLinkSettings.SubToolType, SubtoolUuid = uuid, SubtoolName = name, Label = label ?? name };

    private static SlotLinkSettings Feature(FeatureItem item) => new()
    {
        Type = SlotLinkSettings.FeatureType,
        FeatureId = item.Id,
        Label = SlotLink.CreateFeature(item.Id, item.Name).Label,
        SubtoolName = item.Name,
    };
}

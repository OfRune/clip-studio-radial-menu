using PaletteNudge.Presets;
using PaletteNudge.Settings;

namespace PaletteNudge.Tests.Presets;

/// <summary>시작할 때 세트 목록과 지금 슬롯 연결 맞추기(preset FR-011, main-app 설계 4.7절).</summary>
public class PresetStartTests
{
    private const int F5 = 0x74;

    [Fact]
    public void 세트가_없고_연결도_없으면_빈_세트_1을_지금_세트로_만든다()
    {
        var settings = PresetStart.Apply(new AppSettings());

        Assert.Equal("세트 1", Assert.Single(settings.Presets).Name);
        Assert.Equal("세트 1", settings.ActivePreset);
        Assert.Empty(settings.Slots);
    }

    [Fact]
    public void 세트가_없고_연결이_있으면_이전_연결_세트로_옮긴다()
    {
        var settings = PresetStart.Apply(new AppSettings { Slots = [Slot(2, "F2", F5)] });

        Assert.Equal(["세트 1", "이전 연결"], settings.Presets.Select(preset => preset.Name));
        Assert.Equal("이전 연결", settings.ActivePreset);
        var moved = settings.Presets[1].Slots;
        Assert.Equal([1, 2, 3, 4, 5, 6, 7, 8], moved.Select(slot => slot.No));
        Assert.All(moved, slot => Assert.Null(slot.Key));
        Assert.Equal("F2", moved[1].Link?.FeatureId);
        Assert.Equal(F5, Assert.Single(settings.Slots).Key?.Vk);
    }

    [Theory]
    [InlineData("B", "B")]
    [InlineData(null, "A")]
    [InlineData("없는 세트", "A")]
    public void 연결이_모두_비어_있으면_지금_세트나_첫_세트를_쓰고_슬롯_키는_그대로다(string? active, string expected)
    {
        var settings = PresetStart.Apply(new AppSettings
        {
            Slots = [new SlotSettings { No = 1, Key = new SlotKeySettings { Vk = F5 } }],
            Presets = [Preset("A", Slot(1, "FA")), Preset("B", Slot(1, "FB"))],
            ActivePreset = active,
        });

        Assert.Equal((2, expected), (settings.Presets.Count, settings.ActivePreset));
        Assert.Equal(("F" + expected, F5), (settings.Slots[0].Link?.FeatureId, settings.Slots[0].Key?.Vk));
    }

    [Fact]
    public void 지금_세트와_같으면_서브툴_이름이_달라도_받은_설정_그대로다()
    {
        var slot = Slot(1, "F1");
        var settings = new AppSettings
        {
            Slots = [slot with { Link = slot.Link! with { SubtoolName = "바뀐 이름" } }],
            Presets = [Preset("A", Slot(1, "F1"))],
            ActivePreset = "A",
        };

        Assert.Same(settings, PresetStart.Apply(settings));
    }

    [Fact]
    public void 다른_세트와_같으면_그_세트를_지금_세트로_삼는다()
    {
        var settings = PresetStart.Apply(new AppSettings
        {
            Slots = [Slot(1, "F2")],
            Presets = [Preset("A", Slot(1, "F1")), Preset("B", Slot(1, "F2"))],
            ActivePreset = "A",
        });

        Assert.Equal((2, "B"), (settings.Presets.Count, settings.ActivePreset));
    }

    [Fact]
    public void 어느_세트와도_다르면_번호를_붙여_옮기고_다시_해도_늘지_않는다()
    {
        var settings = PresetStart.Apply(new AppSettings
        {
            Slots = [Slot(1, "F2")],
            Presets = [Preset("이전 연결", Slot(1, "F1"))],
            ActivePreset = "이전 연결",
        });

        Assert.Equal(["이전 연결", "이전 연결 2"], settings.Presets.Select(preset => preset.Name));
        Assert.Equal("F1", settings.Presets[0].Slots[0].Link?.FeatureId);
        Assert.Equal("이전 연결 2", settings.ActivePreset);
        Assert.Same(settings, PresetStart.Apply(settings));
    }

    [Fact]
    public void 세트가_20개여도_21번째로_옮기고_다른_세트로_바꾼_뒤에도_남는다()
    {
        var full = Enumerable.Range(1, 20).Select(number => Preset($"P{number}")).ToList();

        var settings = PresetStart.Apply(new AppSettings { Slots = [Slot(1, "F1")], Presets = full, ActivePreset = "P1" });
        Assert.Equal((21, "이전 연결"), (settings.Presets.Count, settings.ActivePreset));

        var switched = PresetStart.Apply(settings with { Slots = [], ActivePreset = "P1" });
        Assert.Equal("이전 연결", switched.Presets[20].Name);
    }

    [Fact]
    public void 이미_21개면_더_만들지_않고_슬롯을_지금_세트에_맞춘다()
    {
        List<PresetSettings> full = [Preset("P1", Slot(1, "F1")), .. Enumerable.Range(2, 20).Select(number => Preset($"P{number}"))];

        var settings = PresetStart.Apply(new AppSettings { Slots = [Slot(1, "F2", F5)], Presets = full, ActivePreset = "P1" });

        Assert.Equal(full, settings.Presets);
        Assert.Equal(("P1", "F1", F5), (settings.ActivePreset, settings.Slots[0].Link?.FeatureId, settings.Slots[0].Key?.Vk));
        Assert.Same(settings, PresetStart.Apply(settings));
    }

    [Fact]
    public void 설정_파일의_빈_이름과_겹치는_이름과_너무_많은_세트는_앞의_것만_쓴다()
    {
        List<PresetSettings> saved = [Preset(""), Preset("A"), Preset("A"), .. Enumerable.Range(1, 25).Select(number => Preset($"P{number}"))];

        var settings = PresetStart.Apply(new AppSettings { Presets = saved, ActivePreset = "P25" });

        Assert.Equal((21, "A", "P20"), (settings.Presets.Count, settings.ActivePreset, settings.Presets[^1].Name));
    }

    private static PresetSettings Preset(string name, params SlotSettings[] slots) => new() { Name = name, Slots = slots };

    private static SlotSettings Slot(int number, string feature, int? key = null) => new()
    {
        No = number,
        Key = key is { } value ? new SlotKeySettings { Vk = value } : null,
        Link = new SlotLinkSettings { Type = SlotLinkSettings.FeatureType, FeatureId = feature, Label = feature, SubtoolName = feature },
    };
}

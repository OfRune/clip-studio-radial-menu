using PaletteNudge.Presets;
using PaletteNudge.Settings;

namespace PaletteNudge.Tests.Presets;

/// <summary>시작할 때 세트 목록 정리하기(preset FR-011).</summary>
public class PresetStartTests
{
    [Fact]
    public void 세트가_없으면_빈_세트_1을_만들고_바로_실행_키는_그대로다()
    {
        SlotSettings direct = new() { No = 2, Key = new SlotKeySettings { Vk = 0x74 }, Link = new SlotLinkSettings { Type = SlotLinkSettings.FeatureType, FeatureId = "F2" } };

        var settings = PresetStart.Apply(new AppSettings { Slots = [direct] });

        var preset = Assert.Single(settings.Presets);
        Assert.Equal(("세트 1", null), (preset.Name, preset.Key));
        Assert.Empty(preset.Slots);
        Assert.Same(direct, Assert.Single(settings.Slots));
    }

    [Fact]
    public void 정리할_것이_없으면_받은_설정_그대로다()
    {
        var settings = new AppSettings { Presets = [new PresetSettings { Name = "A" }] };

        Assert.Same(settings, PresetStart.Apply(settings));
    }

    [Fact]
    public void 설정_파일의_빈_이름과_겹치는_이름과_너무_많은_세트는_앞의_것만_쓴다()
    {
        string[] names = ["", "A", "A", .. Enumerable.Range(1, 25).Select(number => $"P{number}")];

        var settings = PresetStart.Apply(new AppSettings { Presets = [.. names.Select(name => new PresetSettings { Name = name })] });

        Assert.Equal((20, "A", "P19"), (settings.Presets.Count, settings.Presets[0].Name, settings.Presets[^1].Name));
    }
}

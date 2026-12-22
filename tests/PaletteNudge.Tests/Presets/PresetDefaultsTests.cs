using PaletteNudge.Features;
using PaletteNudge.Presets;
using PaletteNudge.Settings;

namespace PaletteNudge.Tests.Presets;

/// <summary>처음 실행할 때 넣는 작업 단계별 프리셋 3개(main-app 설계 8.3절 D13).</summary>
public class PresetDefaultsTests
{
    [Fact]
    public void 처음에_D13_기능으로_만든_프리셋_3개를_슬롯_8개씩_넣는다()
    {
        var settings = PresetDefaults.Apply(new AppSettings(), FeatureDb.BuiltIn);

        Assert.True(settings.PresetDefaultsApplied);
        Assert.Equal(["스케치", "선화·채색", "마무리"], settings.Presets.Select(preset => preset.Name));
        Assert.All(settings.Presets, preset =>
        {
            Assert.Equal([1, 2, 3, 4, 5, 6, 7, 8], preset.Slots.Select(slot => slot.No));
            Assert.All(preset.Slots, slot => Assert.Equal(SlotLinkSettings.FeatureType, slot.Link?.Type));
        });
        var sketch = settings.Presets[0].Slots[0].Link!;
        Assert.Equal(("F0292", "보기 왼쪽으로 회전", "보기 왼쪽으로 회전"), (sketch.FeatureId, sketch.SubtoolName, sketch.Label));
        Assert.Empty(settings.Slots);
        Assert.Null(settings.ActivePreset);
    }

    [Fact]
    public void 기본_프리셋은_모두_D13_먼저_볼_기능이다()
    {
        var first = FeatureDb.BuiltIn.Items.Where(item => item.IsFirst).Select(item => item.Id).ToHashSet();

        Assert.All(PresetDefaults.Presets.SelectMany(preset => preset.FeatureIds), id => Assert.Contains(id, first));
        Assert.Equal(first.Order(), PresetDefaults.Presets.SelectMany(preset => preset.FeatureIds).Distinct().Order());
    }

    [Fact]
    public void 한_번_넣으면_다시_넣지_않아_지운_기본_프리셋이_돌아오지_않는다()
    {
        var settings = new AppSettings { PresetDefaultsApplied = true };

        Assert.Same(settings, PresetDefaults.Apply(settings, FeatureDb.BuiltIn));
    }

    [Fact]
    public void 같은_이름의_프리셋은_건너뛰고_20개를_넘기지_않으며_DB에_없는_기능은_빈_슬롯이다()
    {
        var saved = Enumerable.Range(1, 18).Select(number => new PresetSettings { Name = $"P{number}" }).Append(new PresetSettings { Name = "스케치" });
        var db = FeatureDb.FromText("id,kind,stage,name,description,command,defaultKeys,steps\nF0325,shortcut,보기,자에 스냅,,viewsnapruler,Ctrl+1,\n");

        var settings = PresetDefaults.Apply(new AppSettings { Presets = [.. saved] }, db);

        Assert.Equal(20, settings.Presets.Count);
        Assert.Equal(["스케치", "선화·채색"], settings.Presets.Skip(18).Select(preset => preset.Name));
        Assert.Empty(settings.Presets[18].Slots);
        var line = settings.Presets[19].Slots;
        Assert.Equal("F0325", line[0].Link?.FeatureId);
        Assert.All(line.Skip(1), slot => Assert.Null(slot.Link));
    }
}

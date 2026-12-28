using PaletteNudge.Features;
using PaletteNudge.Presets;
using PaletteNudge.Settings;

namespace PaletteNudge.Tests.Presets;

/// <summary>처음 상태로 시작할 때 넣는 기본 세트 2개(preset FR-061).</summary>
public class PresetDefaultsTests
{
    [Fact]
    public void F1_그리기에는_서브툴_8개가_F2_편집에는_올가미_선택과_기능_7개가_있다()
    {
        var sets = PresetDefaults.Create(FeatureDb.BuiltIn);

        Assert.Equal([("그리기", 0x70, "F1"), ("편집", 0x71, "F2")], sets.Select(set => (set.Name, set.Key!.Vk, set.Key.Name)));
        Assert.All(sets, set => Assert.Equal([1, 2, 3, 4, 5, 6, 7, 8], set.Slots.Select(slot => slot.No)));
        Assert.All(sets.SelectMany(set => set.Slots), slot => Assert.Null(slot.Key));
        Assert.Equal(
            ["G펜", "연필", "지우개(딱딱함)", "채우기(다른 레이어 참조)", "에워싸고 칠하기", "수채 둥근 붓", "에어브러시(부드러움)", "색 혼합"],
            sets[0].Slots.Select(slot => slot.Link!.Label));
        var subTools = sets[0].Slots.Append(sets[1].Slots[0]).Select(slot => slot.Link!).ToList();
        Assert.All(subTools, link => Assert.Equal((SlotLinkSettings.SubToolType, 32), (link.Type, link.SubtoolUuid.Length)));
        Assert.Equal(9, subTools.Select(link => link.SubtoolUuid).Distinct().Count());
        Assert.Equal("올가미 선택", subTools[^1].Label);
        Assert.Equal(["F0272", "F0274", "F0087", "F0090", "F0237", "F0079", "F0298"], sets[1].Slots.Skip(1).Select(slot => slot.Link!.FeatureId));
    }

    [Fact]
    public void 기능_DB에_없는_기능은_빈_슬롯이다()
    {
        var db = FeatureDb.FromText("id,kind,stage,name,description,command,defaultKeys,steps\nF0274,shortcut,선택,선택 범위 반전,,invert,,\n");

        var edit = PresetDefaults.Create(db)[1].Slots;

        Assert.Equal(("올가미 선택", null, "선택 범위 반전"), (edit[0].Link?.Label, edit[1].Link, edit[2].Link?.Label));
        Assert.All(edit.Skip(3), slot => Assert.Null(slot.Link));
    }
}

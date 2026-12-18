using PaletteNudge.Settings;
using PaletteNudge.Slots;

namespace PaletteNudge.Tests.Slots;

public class SlotKeyDefaultsTests
{
    [Fact]
    public void 처음_실행이면_F5부터_F9를_넣고_연결은_지킨다()
    {
        var link = new SlotLinkSettings { SubtoolUuid = "G", SubtoolName = "G펜" };

        var settings = SlotKeyDefaults.Apply(new AppSettings { Slots = [new SlotSettings { No = 2, Link = link }] });

        Assert.True(settings.SlotKeyDefaultsApplied);
        Assert.Equal([1, 2, 3, 4, 5], settings.Slots.Select(slot => slot.No));
        Assert.Equal([0x74, 0x75, 0x76, 0x77, 0x78], settings.Slots.Select(slot => slot.Key!.Vk));
        Assert.Equal(["F5", "F6", "F7", "F8", "F9"], settings.Slots.Select(slot => slot.Key!.Name));
        Assert.Same(link, settings.Slots[1].Link);
    }

    [Fact]
    public void 한_슬롯을_지운_뒤_다시_실행해도_비어_있다()
    {
        var first = SlotKeyDefaults.Apply(new AppSettings());
        var saved = first with { Slots = [.. first.Slots.Select(slot => slot.No == 3 ? slot with { Key = null } : slot)] };

        var next = SlotKeyDefaults.Apply(saved);

        Assert.Same(saved, next);
        Assert.Null(next.Slots[2].Key);
    }

    [Fact]
    public void 슬롯_키가_이미_있으면_기본값을_넣지_않고_판단했다고만_표시한다()
    {
        Assert.Null(SlotKeyDefaults.Apply(new AppSettings()).Slots.FirstOrDefault(slot => slot.Key is null));
        var saved = new AppSettings { Slots = [new SlotSettings { No = 1, Key = new SlotKeySettings { Vk = 'Q' } }, null!] };

        var settings = SlotKeyDefaults.Apply(saved);

        Assert.True(settings.SlotKeyDefaultsApplied);
        Assert.Same(saved.Slots, settings.Slots);
        var cleared = SlotKeyDefaults.Apply(settings with { Slots = [] });
        Assert.Empty(cleared.Slots);
    }
}

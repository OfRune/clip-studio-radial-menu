using PaletteNudge.Logging;
using PaletteNudge.Overlay;
using PaletteNudge.Settings;
using PaletteNudge.Slots;

namespace PaletteNudge.Tests.Overlay;

/// <summary>오버레이 내용(mapping-overlay FR-009, FR-010, ui-ux FR-045).</summary>
public class OverlayViewModelTests
{
    private const int F5 = 0x74;

    private readonly List<TaskCompletionSource> _delays = [];

    [Fact]
    public void 아이콘_여덟_개에_슬롯_번호를_보이고_마우스를_올리면_슬롯_키_표시_이름_설명을_보인다()
    {
        var slots = Slots(
            new SlotSettings { No = 1, Key = new SlotKeySettings { Vk = F5 }, Link = Link("둥근 펜", "") },
            new SlotSettings { No = 2, Link = Link("저장", "작업을 저장한다.") },
            new SlotSettings { No = 3, Key = new SlotKeySettings { Vk = F5 + 1 } });

        var overlay = Create(slots);

        Assert.Equal([1, 2, 3, 4, 5, 6, 7, 8], overlay.Icons.Select(icon => icon.Number));
        Assert.Equal("F5 · 둥근 펜", overlay.Icons[0].ToolTipText);
        Assert.Equal("저장\n작업을 저장한다.", overlay.Icons[1].ToolTipText);
        Assert.Equal("슬롯 3 (F6): 연결 없음", overlay.Icons[2].ToolTipText);
        Assert.Equal("슬롯 4: 연결 없음", overlay.Icons[3].ToolTipText);
    }

    [Fact]
    public void 슬롯_키와_보낼_수_있는_연결이_모두_있어야_채워진_아이콘으로_보인다()
    {
        var slots = Slots(
            new SlotSettings { No = 1, Key = new SlotKeySettings { Vk = F5 }, Link = KeysLink("Ctrl+F13") },
            new SlotSettings { No = 2, Link = KeysLink("Ctrl+F14") },
            new SlotSettings { No = 3, Key = new SlotKeySettings { Vk = F5 + 2 }, Link = Link("둥근 펜", "") },
            new SlotSettings { No = 4, Key = new SlotKeySettings { Vk = F5 + 3 } });

        var overlay = Create(slots);

        Assert.Equal([true, false, false, false, false], overlay.Icons.Take(5).Select(icon => icon.IsReady));
    }

    [Fact]
    public void 슬롯_키를_지우거나_다시_지정하면_바로_바뀐다()
    {
        var slots = Slots(new SlotSettings { No = 1, Key = new SlotKeySettings { Vk = F5 }, Link = KeysLink("Ctrl+F13") });
        var overlay = Create(slots);

        slots.Slots[0].Clear();
        Assert.False(overlay.Icons[0].IsReady);

        slots.Slots[0].StartCapture();
        slots.Slots[0].Press(F5, hasModifier: false);
        Assert.True(overlay.Icons[0].IsReady);
    }

    [Fact]
    public void 연결이나_표시_이름을_바꾸면_바로_바뀐다()
    {
        var slots = Slots(new SlotSettings { No = 1, Link = Link("둥근 펜", "") });
        var overlay = Create(slots);

        slots.Slots[0].Label = "펜";
        Assert.Equal("펜", overlay.Icons[0].ToolTipText);

        slots.Unlink(slots.Slots[0]);
        Assert.Equal("슬롯 1: 연결 없음", overlay.Icons[0].ToolTipText);
    }

    [Theory]
    [InlineData("small", 32)]
    [InlineData("normal", 40)]
    [InlineData("large", 52)]
    [InlineData("huge", 40)]
    public void 크기는_세_단계이고_모르는_값은_보통이다(string size, double iconSize) =>
        Assert.Equal(iconSize, Create(Slots(), new OverlaySettings { Size = size }).IconSize);

    [Theory]
    [InlineData(100, 1.0)]
    [InlineData(30, 0.3)]
    [InlineData(5, 0.3)]
    [InlineData(150, 1.0)]
    public void 불투명도는_30에서_100퍼센트다(int opacity, double expected) =>
        Assert.Equal(expected, Create(Slots(), new OverlaySettings { Opacity = opacity }).Opacity, 3);

    [Fact]
    public void 설정을_바꾸면_바로_알린다()
    {
        var overlay = Create(Slots());
        var changed = 0;
        overlay.PropertyChanged += (_, _) => changed++;

        overlay.UseSettings(new OverlaySettings { Enabled = false, Size = "large" });

        Assert.Equal((1, false, 52.0), (changed, overlay.IsEnabled, overlay.IconSize));
    }

    [Fact]
    public async Task 보낸_슬롯을_잠깐_강조하고_강조_중에_다시_보내면_마지막부터_다시_잰다()
    {
        var overlay = Create(Slots());

        var first = overlay.FlashAsync(2);
        Assert.True(overlay.Icons[1].IsFlashing);
        var second = overlay.FlashAsync(2);
        _delays[0].SetResult();
        await first;
        Assert.True(overlay.Icons[1].IsFlashing);
        _delays[1].SetResult();
        await second;

        Assert.False(overlay.Icons[1].IsFlashing);
        Assert.All(overlay.Icons.Where(icon => icon.Number != 2), icon => Assert.False(icon.IsFlashing));
        await overlay.FlashAsync(9);
        Assert.Equal(2, _delays.Count);
    }

    private static SlotLinkSettings Link(string name, string description) =>
        new() { SubtoolUuid = name, SubtoolName = name, Description = description };

    private static SlotLinkSettings KeysLink(string keys) =>
        new() { Type = SlotLinkSettings.KeysType, Label = keys, Keys = keys };

    private static SlotListViewModel Slots(params SlotSettings[] saved) => new(saved, NullLog.Instance);

    private OverlayViewModel Create(SlotListViewModel slots, OverlaySettings? settings = null) =>
        new(slots, settings ?? new OverlaySettings(), _ =>
        {
            var delay = new TaskCompletionSource();
            _delays.Add(delay);
            return delay.Task;
        });
}

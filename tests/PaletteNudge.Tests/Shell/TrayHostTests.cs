using System.Windows.Forms;
using PaletteNudge.Logging;
using PaletteNudge.Overlay;
using PaletteNudge.Presets;
using PaletteNudge.Settings;
using PaletteNudge.Shell;
using PaletteNudge.Slots;

namespace PaletteNudge.Tests.Shell;

/// <summary>트레이 메뉴의 프리셋 목록(preset FR-012)과 오버레이 켜기/끄기(app-ui, mapping-overlay FR-009).</summary>
public class TrayHostTests
{
    [Fact]
    public void 프리셋_목록을_보이고_적용_중인_것에_표시하며_고르면_적용한다()
    {
        var link = new SlotLinkSettings { Type = SlotLinkSettings.FeatureType, FeatureId = "F0325", Label = "자에 스냅", SubtoolName = "자에 스냅" };
        var slots = new SlotListViewModel(new SlotSettings?[SlotListViewModel.SlotCount], NullLog.Instance);
        var presets = new PresetListViewModel(
            [new PresetSettings { Name = "빈 슬롯" }, new PresetSettings { Name = "선화 & 채색", Slots = [new SlotSettings { No = 1, Link = link }] }],
            "빈 슬롯",
            slots,
            _ => true);
        using var menu = new ToolStripMenuItem();

        TrayHost.FillPresets(menu.DropDownItems, presets);
        var items = menu.DropDownItems.Cast<ToolStripMenuItem>().ToList();
        Assert.Equal(["빈 슬롯", "선화 && 채색"], items.Select(item => item.Text));
        Assert.Equal([true, false], items.Select(item => item.Checked));
        items[1].PerformClick();

        Assert.Equal(("선화 & 채색", "F0325"), (presets.ActiveName, slots.Slots[0].Link?.FeatureId));
        TrayHost.FillPresets(menu.DropDownItems, presets);
        Assert.Equal([false, true], menu.DropDownItems.Cast<ToolStripMenuItem>().Select(item => item.Checked));
    }

    [Fact]
    public void 프리셋이_없으면_고를_수_없는_안내_한_줄을_보인다()
    {
        var slots = new SlotListViewModel(new SlotSettings?[SlotListViewModel.SlotCount], NullLog.Instance);
        using var menu = new ToolStripMenuItem();

        TrayHost.FillPresets(menu.DropDownItems, new PresetListViewModel([], null, slots, _ => true));

        var item = Assert.Single(menu.DropDownItems.Cast<ToolStripItem>());
        Assert.Equal(("저장한 프리셋 없음", false), (item.Text, item.Enabled));
    }

    [Fact]
    public void 오버레이_항목을_누르면_켜고_끄며_다른_곳에서_바꿔도_표시가_따라간다()
    {
        var overlay = new OverlaySettingsViewModel(new OverlaySettings { Enabled = true });
        var changes = new List<bool>();
        overlay.Changed += settings => changes.Add(settings.Enabled);
        using var item = TrayHost.OverlayItem(overlay);
        Assert.True(item.Checked);

        item.PerformClick();
        Assert.Equal((false, false), (overlay.IsEnabled, item.Checked));
        item.PerformClick();
        Assert.Equal([false, true], changes);

        overlay.Use(new OverlaySettings { Enabled = false });
        Assert.False(item.Checked);
    }
}

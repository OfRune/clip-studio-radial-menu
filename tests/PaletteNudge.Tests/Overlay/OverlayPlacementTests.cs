using PaletteNudge.Overlay;
using PaletteNudge.Settings;

namespace PaletteNudge.Tests.Overlay;

/// <summary>오버레이 위치(ui-ux FR-045).</summary>
public class OverlayPlacementTests
{
    private static readonly MonitorArea Primary = new(@"\\.\DISPLAY1", 0, 0, 1920, 1040, IsPrimary: true);
    private static readonly MonitorArea Left = new(@"\\.\DISPLAY2", -2560, 0, 0, 1400, IsPrimary: false);

    [Fact]
    public void 처음에는_주_모니터_작업_영역의_아래쪽_가운데에_둔다()
    {
        Assert.Equal((800, 1040 - 60 - OverlayPlacement.BottomMargin), OverlayPlacement.Place([Left, Primary], null, 320, 60));
    }

    [Fact]
    public void 옮긴_위치는_그_모니터가_있으면_그대로_쓴다()
    {
        Assert.Equal((-2000, 300), OverlayPlacement.Place([Primary, Left], new OverlayPosition(@"\\.\DISPLAY2", -2000, 300), 320, 60));
    }

    [Fact]
    public void 그_모니터가_없으면_기본_위치로_돌아온다()
    {
        Assert.Equal((800, 956), OverlayPlacement.Place([Primary, Left], new OverlayPosition(@"\\.\DISPLAY3", -2000, 300), 320, 60));
    }

    [Theory]
    [InlineData(1900, 1030, 1600, 980)]
    [InlineData(500, 300, -320, 300)]
    [InlineData(-3000, -50, -2560, 0)]
    public void 창이_그_모니터의_작업_영역을_벗어나면_그_모니터_안으로_들인다(int x, int y, int expectedX, int expectedY)
    {
        var monitor = x == 1900 ? Primary.Name : Left.Name;

        Assert.Equal((expectedX, expectedY), OverlayPlacement.Place([Primary, Left], new OverlayPosition(monitor, x, y), 320, 60));
    }

    [Fact]
    public void 창이_작업_영역보다_크면_왼쪽_위를_맞춘다()
    {
        Assert.Equal((0, 0), OverlayPlacement.Place([Primary], new OverlayPosition(Primary.Name, 50, 50), 2500, 1200));
    }

    [Fact]
    public void 주_모니터를_모르면_첫_모니터에_두고_모니터가_없으면_왼쪽_위에_둔다()
    {
        Assert.Equal((-1440, 1316), OverlayPlacement.Place([Left], null, 320, 60));
        Assert.Equal((0, 0), OverlayPlacement.Place([], null, 320, 60));
    }
}

using PaletteNudge.Overlay;
using PaletteNudge.QuickSlot;
using PaletteNudge.Settings;

namespace PaletteNudge.Tests.QuickSlot;

public class QuickSlotScaleTests
{
    [Theory]
    [InlineData(80, 80)]
    [InlineData(150, 150)]
    [InlineData(112, 110)]
    [InlineData(113, 115)]
    [InlineData(79, 100)]
    [InlineData(151, 100)]
    [InlineData(0, 100)]
    public void 크기를_5_단위로_맞추고_범위를_벗어나면_기본으로_본다(int saved, int expected) =>
        Assert.Equal(expected, QuickSlotScale.Normalize(saved));

    [Fact]
    public void 처음_크기는_기본이다() => Assert.Equal(QuickSlotScale.Default, new AppSettings().QuickSlotScale);

    [Theory]
    [InlineData(1.5, 1920, 1040, 1.5)]
    [InlineData(1.5, 1920, 500, 1.25)]
    [InlineData(1.5, 456, 1040, 1.2)]
    [InlineData(1.0, 1920, 500, 1.0)]
    public void 작업_영역보다_크면_들어가는_만큼만_줄인다(double scale, int width, int height, double expected)
    {
        var monitor = new MonitorArea("주", 100, 50, 100 + width, 50 + height, IsPrimary: true);

        Assert.Equal(expected, QuickSlotScale.Fit(scale, monitor, 380, 400), 6);
    }

    [Fact]
    public void 바꾼_크기만_알리고_기본값으로_되돌린다()
    {
        var size = new QuickSlotSizeViewModel(120);
        var changes = new List<int>();
        size.Changed += changes.Add;

        size.Percent = 120;
        size.Percent = 140;
        Assert.Equal("140%", size.PercentText);
        Assert.True(size.CanReset);
        size.Reset();

        Assert.Equal([140, 100], changes);
        Assert.False(size.CanReset);
    }
}

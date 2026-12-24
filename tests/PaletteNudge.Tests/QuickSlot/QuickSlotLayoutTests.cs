using System.Windows;
using System.Windows.Media;
using PaletteNudge.Overlay;
using PaletteNudge.QuickSlot;

namespace PaletteNudge.Tests.QuickSlot;

/// <summary>원형 퀵슬롯의 방향과 위치(ui-ux FR-037, FR-038).</summary>
public class QuickSlotLayoutTests
{
    private static readonly MonitorArea Primary = new("A", 0, 0, 1920, 1040, true);
    private static readonly MonitorArea Left = new("B", -1280, 0, 0, 984, false);

    [Theory]
    [InlineData(0, -100, 1)]
    [InlineData(100, -100, 2)]
    [InlineData(100, 0, 3)]
    [InlineData(100, 100, 4)]
    [InlineData(0, 100, 5)]
    [InlineData(-100, 100, 6)]
    [InlineData(-100, 0, 7)]
    [InlineData(-100, -100, 8)]
    [InlineData(-10, -100, 1)]
    [InlineData(0, -5000, 1)]
    [InlineData(0, -80, 1)]
    [InlineData(0, -79, null)]
    [InlineData(0, 0, null)]
    public void 위쪽이_1번이고_시계_방향이며_가운데에서는_고르지_않는다(int x, int y, int? expected) =>
        Assert.Equal(expected, new QuickSlotCircle(500, 400, 80, 180).PieceAt((500 + x, 400 + y)));

    [Theory]
    [InlineData(900, 500, 700, 300)]
    [InlineData(5, 5, 0, 0)]
    [InlineData(1919, 1039, 1520, 640)]
    public void 커서를_가운데에_두고_화면을_벗어나면_안으로_민다(int cursorX, int cursorY, int x, int y) =>
        Assert.Equal((x, y), QuickSlotLayout.Place(Primary, (cursorX, cursorY), 400, 400));

    [Theory]
    [InlineData(0, 215, true, null)]
    [InlineData(61, 201, true, null)]
    [InlineData(-61, 227, true, null)]
    [InlineData(0, 190, false, 5)]
    [InlineData(64, 215, false, 5)]
    [InlineData(0, 230, false, 5)]
    public void 세트_줄은_원의_일부이지만_조각은_고르지_않으며_원과의_틈은_바깥이다(int x, int y, bool isInside, int? piece)
    {
        foreach (var scale in new[] { 1, 2 })
        {
            var circle = new QuickSlotCircle(500, 400, QuickSlotLayout.InnerRadius * scale, QuickSlotLayout.OuterRadius * scale);
            var cursor = (500 + x * scale, 400 + y * scale);
            Assert.Equal((isInside, piece), (circle.Contains(cursor), circle.PieceAt(cursor)));
        }
    }

    [Fact]
    public void 화면_아래에서는_세트_줄까지_보이게_민다()
    {
        Assert.Equal((700, 300), QuickSlotLayout.Place(Primary, (900, 500), 400, 440));
        Assert.Equal((700, 600), QuickSlotLayout.Place(Primary, (900, 1039), 400, 440));
    }

    [Theory]
    [InlineData(10, 10, "A")]
    [InlineData(-1, 10, "B")]
    [InlineData(500, 1070, "A")]
    [InlineData(-500, 1070, "B")]
    public void 커서가_있는_모니터를_고르고_작업_표시줄_위면_가장_가까운_모니터를_고른다(int x, int y, string expected) =>
        Assert.Equal(expected, QuickSlotLayout.MonitorAt([Primary, Left], (x, y))?.Name);

    [Fact]
    public void 조각_모양은_원_안에서_자기_방향에_놓인다()
    {
        var bounds = Enumerable.Range(1, 8).Select(number => QuickSlotLayout.ShapeOf(number).Bounds).ToList();

        Assert.True(bounds[0].Bottom < QuickSlotLayout.Center && bounds[4].Top > QuickSlotLayout.Center);
        Assert.True(bounds[2].Left > QuickSlotLayout.Center && bounds[6].Right < QuickSlotLayout.Center);
        Assert.All(bounds, bound => Assert.True(bound.Left >= 0 && bound.Top >= 0 && bound.Right <= QuickSlotLayout.Size && bound.Bottom <= QuickSlotLayout.Size));
    }

    [Fact]
    public void 안내_표시는_조각_안에_있고_글자_칸과_겹치지_않는다()
    {
        foreach (var number in Enumerable.Range(1, 8))
        {
            var bounds = new Rect(QuickSlotLayout.MarkPositionOf(number), new Size(QuickSlotLayout.MarkSize, QuickSlotLayout.MarkSize));
            var label = new Rect(QuickSlotLayout.LabelPositionOf(number), new Size(QuickSlotLayout.LabelWidth, QuickSlotLayout.LabelHeight));

            Assert.True(QuickSlotLayout.ShapeOf(number).FillContains(new EllipseGeometry(bounds)), $"{number}번: {bounds}");
            Assert.False(bounds.IntersectsWith(label), $"{number}번: {bounds}, {label}");
        }
    }
}

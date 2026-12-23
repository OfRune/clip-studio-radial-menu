using System.Windows;
using System.Windows.Media;

namespace PaletteNudge.QuickSlot;

/// <summary>
/// 색 영역의 크기와 자리마다의 색(ui-ux FR-050). 사각형은 오른쪽으로 갈수록 채도가, 위로 갈수록 명도가 높고, 막대는 위에서 아래로 색상이 바뀐다.
/// CSP는 화면에 그려진 색을 가져가므로, 이 계산은 미리보기에만 쓴다.
/// </summary>
internal static class ColorPalette
{
    /// <summary>채도·명도 사각형의 크기. 막대의 높이도 같다. 아래 값은 모두 화면 배율을 적용하기 전 픽셀이다.</summary>
    public const double Width = 72;
    public const double Height = 85;
    public const double HueWidth = 14;

    /// <summary>가장자리의 이만큼은 끝 색으로 채워, 흰색과 검은색처럼 끝에 있는 색도 고를 수 있게 한다.</summary>
    public const double Edge = 2;

    /// <summary>색상 막대의 색. 위에서 아래로 같은 간격이다.</summary>
    public static IReadOnlyList<Color> HueStops { get; } =
    [
        Color.FromRgb(255, 0, 0), Color.FromRgb(255, 255, 0), Color.FromRgb(0, 255, 0), Color.FromRgb(0, 255, 255),
        Color.FromRgb(0, 0, 255), Color.FromRgb(255, 0, 255), Color.FromRgb(255, 0, 0),
    ];

    /// <summary>막대에서 그 높이의 색상.</summary>
    public static Color HueAt(double y)
    {
        var at = Ratio(y, Height) * (HueStops.Count - 1);
        var index = Math.Min((int)at, HueStops.Count - 2);
        return Mix(HueStops[index], HueStops[index + 1], at - index);
    }

    /// <summary>사각형에서 그 자리의 색.</summary>
    public static Color ColorAt(Color hue, Point point) =>
        Mix(Mix(Colors.White, hue, Ratio(point.X, Width)), Colors.Black, Ratio(point.Y, Height));

    /// <summary>밖으로 끌고 나간 자리를 안쪽 끝으로 당긴다. 맨 가장자리 픽셀은 옆 색과 섞여 그려질 수 있어 뺀다.</summary>
    public static Point Clamp(Point point, double width) =>
        new(Math.Clamp(point.X, 1, width - 1), Math.Clamp(point.Y, 1, Height - 1));

    private static double Ratio(double value, double size) => Math.Clamp((value - Edge) / (size - 2 * Edge), 0, 1);

    private static Color Mix(Color from, Color to, double ratio)
    {
        byte Channel(byte a, byte b) => (byte)Math.Round(a + (b - a) * ratio);
        return Color.FromRgb(Channel(from.R, to.R), Channel(from.G, to.G), Channel(from.B, to.B));
    }
}

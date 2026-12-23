using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace PaletteNudge.QuickSlot;

/// <summary>
/// 색 영역의 크기와 자리마다의 색(ui-ux FR-050). 고리는 위쪽의 빨강에서 시계 방향으로 색상이 바뀌고,
/// 사각형은 오른쪽으로 갈수록 채도가, 위로 갈수록 명도가 높다. CSP는 화면에 그려진 색을 가져간다.
/// </summary>
internal static class ColorPalette
{
    /// <summary>색 영역 한 변의 길이. 고리의 중심이 가운데다. 아래 값은 모두 화면 배율을 적용하기 전 픽셀이다.</summary>
    public const double Size = 2 * QuickSlotLayout.InnerRadius;
    public const double Center = Size / 2;

    /// <summary>채도·명도 사각형 한 변의 길이.</summary>
    public const double Side = 74;

    public const double RingInner = 60;
    public const double RingOuter = 71;

    /// <summary>고리의 폭이 좁아, 안팎으로 이 반지름까지는 눌러도 고리를 잡은 것으로 본다.</summary>
    public const double GrabInner = 54;
    public const double GrabOuter = 80;

    /// <summary>사각형 가장자리의 이만큼은 끝 색으로 채워, 흰색과 검은색처럼 끝에 있는 색도 고를 수 있게 한다.</summary>
    public const double Edge = 2;

    // 시계 방향으로 60도 간격
    private static readonly Color[] HueStops =
    [
        Color.FromRgb(255, 0, 0), Color.FromRgb(255, 255, 0), Color.FromRgb(0, 255, 0), Color.FromRgb(0, 255, 255),
        Color.FromRgb(0, 0, 255), Color.FromRgb(255, 0, 255), Color.FromRgb(255, 0, 0),
    ];

    /// <summary>색 영역의 가운데에서 그 자리로 이은 선의 방향. 위쪽이 0도이고 시계 방향이다.</summary>
    public static double DegreesAt(Point point) =>
        (Math.Atan2(point.X - Center, Center - point.Y) * 180 / Math.PI + 360) % 360;

    /// <summary>그 방향에서 고리 폭의 한가운데.</summary>
    public static Point RingPointAt(double degrees)
    {
        var radians = degrees * Math.PI / 180;
        const double radius = (RingInner + RingOuter) / 2;
        return new Point(Center + radius * Math.Sin(radians), Center - radius * Math.Cos(radians));
    }

    public static Color HueAt(double degrees)
    {
        var at = degrees / 360 * (HueStops.Length - 1);
        var index = Math.Min((int)at, HueStops.Length - 2);
        return Mix(HueStops[index], HueStops[index + 1], at - index);
    }

    /// <summary>사각형에서 그 자리의 색.</summary>
    public static Color ColorAt(Color hue, Point point) => Mix(Mix(Colors.White, hue, Ratio(point.X)), Colors.Black, Ratio(point.Y));

    /// <summary>사각형 밖으로 끌고 나간 자리를 안쪽 끝으로 당긴다. 맨 가장자리 픽셀은 옆 색과 섞여 그려질 수 있어 뺀다.</summary>
    public static Point Clamp(Point point) => new(Math.Clamp(point.X, 1, Side - 1), Math.Clamp(point.Y, 1, Side - 1));

    /// <summary>방향마다 그 색상을 칠한 그림. 고리 모양은 쓰는 쪽에서 오려 낸다.</summary>
    public static BitmapSource DrawHues()
    {
        // 화면 배율이 커도 흐려 보이지 않게 고리보다 크게 그린다
        const int size = 400;
        var pixels = new int[size * size];
        for (var i = 0; i < pixels.Length; i++)
        {
            var hue = HueAt(DegreesAt(new Point((i % size + 0.5) * Size / size, (i / size + 0.5) * Size / size)));
            pixels[i] = hue.R << 16 | hue.G << 8 | hue.B;
        }

        var bitmap = BitmapSource.Create(size, size, 96, 96, PixelFormats.Bgr32, null, pixels, size * sizeof(int));
        bitmap.Freeze();
        return bitmap;
    }

    private static double Ratio(double value) => Math.Clamp((value - Edge) / (Side - 2 * Edge), 0, 1);

    private static Color Mix(Color from, Color to, double ratio)
    {
        byte Channel(byte a, byte b) => (byte)Math.Round(a + (b - a) * ratio);
        return Color.FromRgb(Channel(from.R, to.R), Channel(from.G, to.G), Channel(from.B, to.B));
    }
}

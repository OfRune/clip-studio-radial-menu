using System.Windows;
using System.Windows.Media;
using PaletteNudge.Overlay;

namespace PaletteNudge.QuickSlot;

/// <summary>화면에 놓인 원(물리 픽셀). 커서가 가리키는 조각을 정한다(ui-ux FR-038).</summary>
/// <param name="InnerRadius">가운데 영역의 반지름. 이 안에서는 조각을 고르지 않는다.</param>
/// <param name="OuterRadius">원의 반지름. 이 밖의 입력은 원 아래의 세트 줄을 빼고 CSP로 간다.</param>
internal sealed record QuickSlotCircle(double CenterX, double CenterY, double InnerRadius, double OuterRadius)
{
    /// <summary>원이나 세트 줄 위인지. 둘 사이의 틈은 바깥이다.</summary>
    public bool Contains((int X, int Y) cursor) => DistanceTo(cursor) <= OuterRadius || IsOnSetRow(cursor);

    /// <summary>커서가 있는 방향의 조각 번호(1~8). 가운데나 세트 줄 위면 null. 고리 바깥도 방향으로 정한다.</summary>
    public int? PieceAt((int X, int Y) cursor)
    {
        if (DistanceTo(cursor) < InnerRadius || IsOnSetRow(cursor))
        {
            return null;
        }

        var (x, y) = (cursor.X - CenterX, cursor.Y - CenterY);
        // 위쪽을 0도로 하고 시계 방향으로 잰다
        var degrees = Math.Atan2(x, -y) * 180 / Math.PI + 360;
        return (int)Math.Round(degrees / QuickSlotLayout.PieceDegrees, MidpointRounding.AwayFromZero) % QuickSlotLayout.PieceCount + 1;
    }

    private bool IsOnSetRow((int X, int Y) cursor)
    {
        var scale = OuterRadius / QuickSlotLayout.OuterRadius;
        var (x, y) = ((cursor.X - CenterX) / scale, (cursor.Y - CenterY) / scale + QuickSlotLayout.Center - QuickSlotLayout.SetRowTop);
        return Math.Abs(x) <= QuickSlotLayout.SetRowWidth / 2 && y is >= 0 and <= QuickSlotLayout.SetRowHeight;
    }

    private double DistanceTo((int X, int Y) cursor) => Math.Sqrt(Math.Pow(cursor.X - CenterX, 2) + Math.Pow(cursor.Y - CenterY, 2));
}

/// <summary>원형 퀵슬롯의 크기와 모양, 놓을 위치(ui-ux FR-037). 1번 조각은 위쪽이고 이후 시계 방향이다.</summary>
internal static class QuickSlotLayout
{
    public const int PieceCount = 8;
    public const double PieceDegrees = 360.0 / PieceCount;

    /// <summary>원을 그리는 칸 한 변의 길이이자 창의 폭. 아래 값은 모두 화면 배율을 적용하기 전 픽셀이다.</summary>
    public const double Size = 380;
    public const double Center = Size / 2;
    public const double OuterRadius = 186;
    public const double InnerRadius = 82;

    /// <summary>원 아래의 세트 줄(FR-054). 창의 높이는 이 줄까지다.</summary>
    public const double SetRowTop = 390;
    public const double SetRowWidth = 124;
    public const double SetRowHeight = 28;
    public const double Height = SetRowTop + SetRowHeight;

    public const double LabelWidth = 88;
    public const double LabelHeight = 60;

    /// <summary>설정 창의 조각 구석에 두는 안내 표시의 지름(FR-058).</summary>
    public const double MarkSize = 16;

    /// <summary>조각 하나의 모양. 창 왼쪽 위가 원점이다.</summary>
    public static Geometry ShapeOf(int number)
    {
        var middle = (number - 1) * PieceDegrees;
        var (start, end) = (middle - PieceDegrees / 2, middle + PieceDegrees / 2);
        var shape = new StreamGeometry();
        using (var context = shape.Open())
        {
            context.BeginFigure(PointAt(start, OuterRadius), isFilled: true, isClosed: true);
            context.ArcTo(PointAt(end, OuterRadius), new Size(OuterRadius, OuterRadius), 0, false, SweepDirection.Clockwise, true, true);
            context.LineTo(PointAt(end, InnerRadius), true, true);
            context.ArcTo(PointAt(start, InnerRadius), new Size(InnerRadius, InnerRadius), 0, false, SweepDirection.Counterclockwise, true, true);
        }

        shape.Freeze();
        return shape;
    }

    /// <summary>번호와 이름을 적을 칸의 왼쪽 위.</summary>
    public static Point LabelPositionOf(int number)
    {
        var center = PointAt((number - 1) * PieceDegrees, (OuterRadius + InnerRadius) / 2);
        return new Point(center.X - LabelWidth / 2, center.Y - LabelHeight / 2);
    }

    /// <summary>조각의 바깥쪽 구석에 두는 안내 표시의 왼쪽 위. 글자 칸과 겹치지 않게 시계 방향 쪽으로 치우친다.</summary>
    public static Point MarkPositionOf(int number)
    {
        var center = PointAt((number - 1) * PieceDegrees + 18.5, OuterRadius - 15);
        return new Point(center.X - MarkSize / 2, center.Y - MarkSize / 2);
    }

    /// <summary>커서가 있는 모니터. 작업 표시줄 위처럼 어느 작업 영역에도 없으면 가장 가까운 모니터.</summary>
    public static MonitorArea? MonitorAt(IReadOnlyList<MonitorArea> monitors, (int X, int Y) cursor) =>
        monitors.MinBy(monitor => DistanceTo(cursor.X, monitor.Left, monitor.Right) + DistanceTo(cursor.Y, monitor.Top, monitor.Bottom));

    /// <summary>커서를 원의 가운데에 둔 창의 왼쪽 위(물리 픽셀). 작업 영역을 벗어나면 안으로 민다.</summary>
    public static (int X, int Y) Place(MonitorArea monitor, (int X, int Y) cursor, int width, int height) =>
        (Math.Max(monitor.Left, Math.Min(cursor.X - width / 2, monitor.Right - width)),
            Math.Max(monitor.Top, Math.Min(cursor.Y - width / 2, monitor.Bottom - height)));

    private static long DistanceTo(int value, int from, int to) => Math.Max(0, Math.Max((long)from - value, (long)value - (to - 1)));

    private static Point PointAt(double degrees, double radius)
    {
        var radians = degrees * Math.PI / 180;
        return new Point(Center + radius * Math.Sin(radians), Center - radius * Math.Cos(radians));
    }
}

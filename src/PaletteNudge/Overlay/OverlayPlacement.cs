namespace PaletteNudge.Overlay;

/// <summary>모니터 하나의 장치 이름과 작업 영역(작업 표시줄을 뺀 곳). 좌표는 물리 픽셀이다.</summary>
internal sealed record MonitorArea(string Name, int Left, int Top, int Right, int Bottom, bool IsPrimary);

/// <summary>오버레이를 둘 위치를 정한다(ui-ux FR-045).</summary>
internal static class OverlayPlacement
{
    /// <summary>기본 위치에서 작업 영역 아래쪽과 띄울 거리(물리 픽셀).</summary>
    public const int BottomMargin = 24;

    /// <summary>
    /// 저장한 모니터가 있으면 저장한 위치를 쓰되, 해상도나 아이콘 크기가 바뀌어 창이 작업 영역을 벗어나면 그 모니터 안으로 들인다.
    /// 그 모니터가 없으면 주 모니터의 아래쪽 가운데.
    /// </summary>
    public static (int X, int Y) Place(IReadOnlyList<MonitorArea> monitors, Settings.OverlayPosition? saved, int width, int height)
    {
        if (saved is not null && monitors.FirstOrDefault(monitor => monitor.Name == saved.Monitor) is { } monitor)
        {
            // 창이 작업 영역보다 크면 왼쪽 위를 맞춘다
            return (Math.Max(monitor.Left, Math.Min(saved.X, monitor.Right - width)), Math.Max(monitor.Top, Math.Min(saved.Y, monitor.Bottom - height)));
        }

        var primary = monitors.FirstOrDefault(monitor => monitor.IsPrimary) ?? monitors.FirstOrDefault();
        return primary is null ? (0, 0)
            : (primary.Left + (primary.Right - primary.Left - width) / 2, primary.Bottom - height - BottomMargin);
    }
}

namespace PaletteNudge.Overlay;

/// <summary>모니터 하나의 장치 이름과 작업 영역(작업 표시줄을 뺀 곳). 좌표는 물리 픽셀이다.</summary>
internal sealed record MonitorArea(string Name, int Left, int Top, int Right, int Bottom, bool IsPrimary);

/// <summary>오버레이를 둘 위치를 정한다(ui-ux FR-045).</summary>
internal static class OverlayPlacement
{
    /// <summary>기본 위치에서 작업 영역 아래쪽과 띄울 거리(물리 픽셀).</summary>
    public const int BottomMargin = 24;

    /// <summary>
    /// 저장한 모니터가 있고 창이 그 모니터의 작업 영역에 걸쳐 있으면 저장한 위치, 아니면 주 모니터의 아래쪽 가운데.
    /// 해상도가 바뀌어 창이 화면 밖으로 나가면 찾을 수 없으므로 기본 위치로 돌아온다.
    /// </summary>
    public static (int X, int Y) Place(IReadOnlyList<MonitorArea> monitors, Settings.OverlayPosition? saved, int width, int height)
    {
        if (saved is not null
            && monitors.FirstOrDefault(monitor => monitor.Name == saved.Monitor) is { } monitor
            && saved.X < monitor.Right && saved.X + width > monitor.Left
            && saved.Y < monitor.Bottom && saved.Y + height > monitor.Top)
        {
            return (saved.X, saved.Y);
        }

        var primary = monitors.FirstOrDefault(monitor => monitor.IsPrimary) ?? monitors.FirstOrDefault();
        return primary is null ? (0, 0)
            : (primary.Left + (primary.Right - primary.Left - width) / 2, primary.Bottom - height - BottomMargin);
    }
}

namespace PaletteNudge.QuickSlot;

/// <summary>모니터 하나의 장치 이름과 작업 영역(작업 표시줄을 뺀 곳). 좌표는 물리 픽셀이다.</summary>
internal sealed record MonitorArea(string Name, int Left, int Top, int Right, int Bottom, bool IsPrimary);

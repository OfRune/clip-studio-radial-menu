using PaletteNudge.Overlay;

namespace PaletteNudge.QuickSlot;

/// <summary>원형 퀵슬롯의 크기(ui-ux FR-057). 퍼센트로 고르고 저장한다.</summary>
internal static class QuickSlotScale
{
    public const int Min = 80;
    public const int Max = 150;
    public const int Step = 5;
    public const int Default = 100;

    /// <summary>고를 수 있는 단위로 맞춘다. 범위를 벗어난 값은 기본으로 본다.</summary>
    public static int Normalize(int percent) =>
        percent is < Min or > Max ? Default : (int)Math.Round((double)percent / Step, MidpointRounding.AwayFromZero) * Step;

    /// <summary>창이 모니터의 작업 영역에 다 들어가게 줄인 배율. 들어가면 그대로다.</summary>
    /// <param name="width">배율이 1일 때 창의 폭(물리 픽셀).</param>
    /// <param name="height">배율이 1일 때 창의 높이(물리 픽셀).</param>
    public static double Fit(double scale, MonitorArea monitor, double width, double height) =>
        Math.Min(scale, Math.Min((monitor.Right - monitor.Left) / width, (monitor.Bottom - monitor.Top) / height));
}

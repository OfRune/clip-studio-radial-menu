namespace PaletteNudge.Settings;

/// <summary>설정 파일(settings.json)에 저장하는 값. 항목은 기능을 만들면서 늘린다.</summary>
internal sealed record AppSettings
{
    public const int SupportedVersion = 1;

    /// <summary>파일 형식의 버전. 형식이 바뀌어도 이전 파일을 읽을 수 있게 함께 저장한다.</summary>
    public int Version { get; init; } = SupportedVersion;

    public CspSettings Csp { get; init; } = new();
}

/// <summary>사용자가 직접 지정한 CSP 경로. 지정하지 않았으면 null(FR-019).</summary>
internal sealed record CspSettings
{
    public string? ExePath { get; init; }

    public string? SettingsDir { get; init; }
}

namespace PaletteNudge.Csp;

/// <summary>찾은 CSP 설치 하나. 파일에 버전 정보가 없으면 <paramref name="Version"/>은 null.</summary>
internal sealed record CspInstall(string ExePath, Version? Version)
{
    /// <summary>지원하는 버전(1.x~5.x)인지. 아니면 CSP 파일을 고치는 기능을 막는다(FR-017).</summary>
    public bool IsSupportedVersion => Version?.Major is >= 1 and <= 5;
}

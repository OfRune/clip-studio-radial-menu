namespace PaletteNudge.Csp;

/// <summary>찾은 CSP 설치 하나. 파일에 버전 정보가 없으면 <paramref name="Version"/>은 null.</summary>
internal sealed record CspInstall(string ExePath, Version? Version)
{
    /// <summary>설치 폴더의 기본 단축키 파일(presetWin_N.spws). 언어별 폴더마다 들어 있다(FR-018).</summary>
    public IReadOnlyList<string> PresetFiles { get; init; } = [];

    /// <summary>동작을 확인한 버전(1.x)인지. 아니면 CSP 파일을 고치는 기능을 막는다(FR-017).</summary>
    public bool IsVerifiedVersion => Version?.Major == 1;
}

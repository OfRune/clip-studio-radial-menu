namespace PaletteNudge.Settings;

/// <summary>설정 파일(settings.json)에 저장하는 값. 항목은 기능을 만들면서 늘린다.</summary>
internal sealed record AppSettings
{
    public const int SupportedVersion = 1;

    /// <summary>파일 형식의 버전. 형식이 바뀌어도 이전 파일을 읽을 수 있게 함께 저장한다.</summary>
    public int Version { get; init; } = SupportedVersion;

    public CspSettings Csp { get; init; } = new();

    /// <summary>키 순서를 보낼 때 키 사이에 둘 간격(ms). 0이면 한 번에 보낸다(FR-006).</summary>
    public int InterKeyDelayMs { get; init; }

    /// <summary>첫 실행의 기준 키 지정 화면을 자동으로 열었는지. 한 번만 연다(FR-031).</summary>
    public bool FirstRunSetupDone { get; init; }

    /// <summary>슬롯 1~5에 지정한 값. 빠진 슬롯은 비어 있는 것으로 본다(FR-001).</summary>
    public IReadOnlyList<SlotSettings> Slots { get; init; } = [];
}

internal sealed record SlotSettings
{
    public int No { get; init; }

    /// <summary>슬롯 키. 지정하지 않았으면 null.</summary>
    public SlotKeySettings? Key { get; init; }
}

internal sealed record SlotKeySettings
{
    /// <summary>Windows 가상 키 코드.</summary>
    public int Vk { get; init; }

    /// <summary>파일을 읽는 사람을 위한 이름. 앱은 쓰지 않는다.</summary>
    public string Name { get; init; } = "";
}

/// <summary>사용자가 직접 지정한 CSP 경로. 지정하지 않았으면 null(FR-019).</summary>
internal sealed record CspSettings
{
    public string? ExePath { get; init; }

    public string? SettingsDir { get; init; }
}

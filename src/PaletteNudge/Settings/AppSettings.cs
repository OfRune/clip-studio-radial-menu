namespace PaletteNudge.Settings;

/// <summary>설정 파일(settings.json)에 저장하는 값. 항목은 기능을 만들면서 늘린다.</summary>
internal sealed record AppSettings
{
    /// <summary>2부터 기능 고르기 연결(feature)을 저장한다. 1인 파일은 그대로 읽고 다음에 저장할 때 2로 적는다.</summary>
    public const int SupportedVersion = 2;

    /// <summary>파일 형식의 버전. 형식이 바뀌어도 이전 파일을 읽을 수 있게 함께 저장한다.</summary>
    public int Version { get; init; } = SupportedVersion;

    public CspSettings Csp { get; init; } = new();

    /// <summary>키 순서를 보낼 때 키 사이에 둘 간격(ms). 0이면 한 번에 보낸다(FR-006).</summary>
    public int InterKeyDelayMs { get; init; }

    /// <summary>첫 실행의 기준 키 지정 화면을 자동으로 열었는지. 한 번만 연다(FR-031).</summary>
    public bool FirstRunSetupDone { get; init; }

    /// <summary>
    /// 기본 슬롯 키(F1~F8)를 넣을지 이미 판단했는지. 한 번만 판단하므로, 사용자가 지운 슬롯 키는 되살아나지 않는다(FR-001).
    /// </summary>
    public bool SlotKeyDefaultsApplied { get; init; }

    /// <summary>기본 프리셋 3개를 넣을지 판단했는지. 사용자가 지운 기본 프리셋을 다시 넣지 않는다.</summary>
    public bool PresetDefaultsApplied { get; init; }

    /// <summary>슬롯 1~8에 지정한 값. 빠진 슬롯은 비어 있는 것으로 본다(FR-001).</summary>
    public IReadOnlyList<SlotSettings> Slots { get; init; } = [];

    /// <summary>원형 퀵슬롯을 부르는 키(ui-ux FR-036). 지정하지 않았으면 null이고 원형 퀵슬롯이 꺼진다.</summary>
    public SlotKeySettings? QuickSlotKey { get; init; }

    /// <summary>연결 상태 오버레이(mapping-overlay FR-009, ui-ux FR-045).</summary>
    public OverlaySettings Overlay { get; init; } = new();

    /// <summary>색 테마의 이름. gray, darkGray 중 하나. 모르는 값은 gray로 본다(app-ui FR-056).</summary>
    public string Theme { get; init; } = "gray";

    /// <summary>원형 퀵슬롯의 크기(%). 80~150이고 5 단위다. 범위를 벗어난 값은 100으로 본다(ui-ux FR-057).</summary>
    public int QuickSlotScale { get; init; } = 100;

    /// <summary>이름을 붙인 슬롯 연결 묶음, 화면 이름은 세트(preset FR-011). 최대 20개.</summary>
    public IReadOnlyList<PresetSettings> Presets { get; init; } = [];

    /// <summary>지금 세트의 이름. 이 세트의 연결은 <see cref="Slots"/>의 연결과 같다(preset FR-011).</summary>
    public string? ActivePreset { get; init; }
}

internal sealed record PresetSettings
{
    public string Name { get; init; } = "";

    /// <summary>슬롯 1~8의 연결. 슬롯 키는 넣지 않는다(preset FR-011).</summary>
    public IReadOnlyList<SlotSettings> Slots { get; init; } = [];
}

internal sealed record OverlaySettings
{
    public const string Small = "small";
    public const string Normal = "normal";
    public const string Large = "large";
    public const int MinOpacity = 30;
    public const int MaxOpacity = 100;

    public bool Enabled { get; init; } = true;

    /// <summary>아이콘 크기. small, normal, large 중 하나. 모르는 값은 normal로 본다.</summary>
    public string Size { get; init; } = Normal;

    /// <summary>불투명도(%). 30~100이고 범위를 벗어난 값은 가까운 끝값으로 본다.</summary>
    public int Opacity { get; init; } = MaxOpacity;

    /// <summary>사용자가 옮긴 위치. 옮기지 않았으면 null이고 주 모니터의 아래쪽 가운데에 둔다.</summary>
    public OverlayPosition? Position { get; init; }
}

/// <summary>오버레이 창 왼쪽 위의 화면 좌표(물리 픽셀)와 그 모니터.</summary>
/// <param name="Monitor">모니터의 장치 이름. 예: \\.\DISPLAY1</param>
internal sealed record OverlayPosition(string Monitor, int X, int Y);

internal sealed record SlotSettings
{
    public int No { get; init; }

    /// <summary>슬롯 키. 지정하지 않았으면 null.</summary>
    public SlotKeySettings? Key { get; init; }

    /// <summary>슬롯 키로 실행할 동작. 슬롯 키와 따로 바꿀 수 있다(FR-003). 연결하지 않았으면 null.</summary>
    public SlotLinkSettings? Link { get; init; }
}

internal sealed record SlotLinkSettings
{
    public const string SubToolType = "subtool";
    public const string KeysType = "keys";
    public const string ToolType = "tool";
    public const string GroupType = "group";

    /// <summary>기능 DB의 항목(단축키 기능, 매크로). 2026-12-22부터 키 조합(keys) 대신 쓴다(D17).</summary>
    public const string FeatureType = "feature";

    /// <summary>연결 방법.</summary>
    public string Type { get; init; } = SubToolType;

    /// <summary>사용자가 정한 표시 이름(1~20자).</summary>
    public string Label { get; init; } = "";

    /// <summary>연결에 대한 설명. 비어 있어도 된다.</summary>
    public string Description { get; init; } = "";

    /// <summary>연결한 서브툴의 고유 ID. 도구·그룹으로 바꾸기(tool, group)이면 그 도구나 그룹의 고유 ID.</summary>
    public string SubtoolUuid { get; init; } = "";

    /// <summary>CSP의 서브툴 이름(도구·그룹이면 그 이름). CSP에서 바뀌면 따라 바뀐다.</summary>
    public string SubtoolName { get; init; } = "";

    /// <summary>
    /// 보낼 키 조합. 예: Ctrl+F13. 키 조합(keys)이 아니면 빈 문자열. 새로 만들 수는 없고 앞서 저장한 연결만 계속 쓴다(D17).
    /// </summary>
    public string Keys { get; init; } = "";

    /// <summary>연결한 기능 DB 항목의 ID. 예: F0005. 기능(feature)이 아니면 빈 문자열.</summary>
    public string FeatureId { get; init; } = "";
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

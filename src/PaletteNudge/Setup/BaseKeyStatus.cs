using PaletteNudge.Strings;
using PaletteNudge.Tools;

namespace PaletteNudge.Setup;

/// <summary>CSP 연결 영역의 기준 키 상태 표의 한 줄(FR-028, FR-033).</summary>
/// <param name="Group">도구와 그룹 이름.</param>
/// <param name="BaseSubTool">기준 서브툴의 그룹 안 위치와 이름. 정할 수 없으면 빈 문자열.</param>
/// <param name="Key">기준 키. 아직 지정하지 않았으면 "지정 필요", 정할 수 없으면 빈 문자열.</param>
/// <param name="State">준비됨, 첫 설정 도움에서 지정, 또는 쓸 수 없는 이유.</param>
internal sealed record BaseKeyStatusRow(string Group, string BaseSubTool, string Key, string State)
{
    public bool IsReady => State == Ui.Get("baseKeys.ready");

    /// <summary>첫 설정 도움에서 기준 키를 지정할 수 있는 그룹인지.</summary>
    public bool NeedsKey => Key == Ui.Get("baseKeys.needed");

    /// <summary>기준 키를 쓸 수 없는 이유. 없으면 빈 문자열.</summary>
    public string ProblemText => IsReady || NeedsKey ? "" : State;

    public string BaseSubToolText => BaseSubTool == "" ? "" : Ui.Format("baseKeys.startsAt", BaseSubTool);

    /// <summary>
    /// 자동 등록 그룹 중 CSP에 있는 그룹을 우선순위대로 보이고, 그 밖에 앱이 지정하는 기준 키(F13~F24, F9~F12)를 가진 그룹을 CSP 순서로 덧붙인다.
    /// 자동 등록 그룹에 아직 기준 키가 없으면 키 대신 "지정 필요"를 보인다(app-ui FR-060).
    /// </summary>
    /// <param name="appKeys">앱이 바로 실행 키와 세트 키로 받는 가상 키 코드. 없으면 null.</param>
    public static IReadOnlyList<BaseKeyStatusRow> CreateAll(
        ToolReadResult read, IReadOnlySet<string>? menuKeys, IReadOnlySet<int>? appKeys = null)
    {
        var builder = new KeySequenceBuilder(read, menuKeys, appKeys);
        var plan = AutoGroupPlanner.Plan(read, menuKeys, appKeys);
        var groups = read.Tools
            .SelectMany(tool => tool.Groups.Select(group => (Title: $"{tool.Name} › {group.Name}", Group: group)))
            .DistinctBy(item => item.Group.Uuid)
            .ToList();
        var auto = AutoGroupTable.GroupUuids
            .Select(uuid => groups.FirstOrDefault(item => item.Group.Uuid == uuid))
            .Where(item => item.Group is not null)
            .Select(item => CreateAuto(item.Title, builder.FindBase(item.Group), plan.Items.FirstOrDefault(planned => planned.Group.Uuid == item.Group.Uuid)));
        var others = groups
            .Where(item => !AutoGroupTable.Contains(item.Group.Uuid)
                && item.Group.SubTools.Any(subTool => KeyValueTable.FindBaseKey(subTool.ShortcutKey) is not null))
            .Select(item => Create(item.Title, builder.FindBase(item.Group)));
        return [.. auto, .. others];
    }

    /// <summary>화면색 추출 단축키의 줄(ui-ux FR-046).</summary>
    public static BaseKeyStatusRow Create(ColorPickKey key) => key switch
    {
        { State: ColorPickKeyState.Assigned, Shortcut: { } shortcut } =>
            new BaseKeyStatusRow(Ui.Get("colorKey.title"), "", shortcut.DisplayName, Ui.Get("baseKeys.ready")),
        { IsChange: true } => new BaseKeyStatusRow(Ui.Get("colorKey.title"), "", Ui.Get("baseKeys.needed"), Ui.Get("baseKeys.planned")),
        _ => new BaseKeyStatusRow(Ui.Get("colorKey.title"), "", "", key.Problem),
    };

    /// <param name="item">이 그룹의 계획. 계획을 세우지 못했으면 null.</param>
    private static BaseKeyStatusRow CreateAuto(string title, BaseResult found, BaseKeyPlanItem? item) => (found.Base, item) switch
    {
        (null, { Base: { } planned }) => new BaseKeyStatusRow(title, Place(planned), Ui.Get("baseKeys.needed"), Ui.Get("baseKeys.planned")),
        (null, { Problem: { Length: > 0 } problem }) => new BaseKeyStatusRow(title, "", "", problem),
        _ => Create(title, found),
    };

    private static BaseKeyStatusRow Create(string title, BaseResult found) => found.Base is { } start
        ? new BaseKeyStatusRow(title, Place(start), start.Key.Name, Ui.Get("baseKeys.ready"))
        : new BaseKeyStatusRow(title, "", "", found.Problem);

    private static string Place(BaseSubTool start) => Ui.Format("setup.place", start.Index + 1, start.SubTool.Name);
}

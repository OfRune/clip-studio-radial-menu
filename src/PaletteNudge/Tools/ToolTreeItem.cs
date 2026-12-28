using PaletteNudge.Relay;
using PaletteNudge.Strings;

namespace PaletteNudge.Tools;

/// <summary>도구 목록의 한 줄.</summary>
/// <param name="Detail">
/// 이름 옆에 보일 내용. 도구는 도구 키, 그룹은 기준 서브툴과 그룹 키, 서브툴은 키 순서다. 쓸 수 없으면 그 이유다.
/// </param>
/// <param name="Keys">서브툴을 고르는 키 순서나 도구·그룹으로 바꾸는 키. 만들 수 없으면 null.</param>
/// <param name="SubToolUuid">서브툴의 고유 ID. 서브툴이 아니면 null.</param>
/// <param name="Switch">도구나 그룹 줄이면 바꾸기 연결의 대상(FR-052). 서브툴이면 null.</param>
internal sealed record ToolTreeItem(
    string Name,
    string Detail,
    IReadOnlyList<ToolTreeItem> Children,
    KeySequence? Keys = null,
    string? SubToolUuid = null,
    SwitchTarget? Switch = null)
{
    /// <summary>화면 읽기 프로그램에 알릴 이름.</summary>
    public string FullText => Detail == "" ? Name : $"{Name}, {Detail}";

    /// <param name="appKeys">앱이 바로 실행 키와 세트 키로 받는 가상 키 코드. 없으면 null.</param>
    /// <param name="stepKeys">앞뒤 서브툴로 가는 CSP의 단축키. null이면 CSP의 기본 단축키다.</param>
    public static List<ToolTreeItem> CreateAll(
        ToolReadResult read, IReadOnlySet<string>? menuKeys, IReadOnlySet<int>? appKeys = null, SubToolStepKeys? stepKeys = null)
    {
        var builder = new KeySequenceBuilder(read, menuKeys, appKeys, stepKeys);
        return read.Tools
            .Select(tool =>
            {
                var result = builder.BuildSwitch(new SwitchTarget(SwitchKind.Tool, tool.Uuid))!;
                return new ToolTreeItem(
                    tool.Name,
                    DescribeKey(result, keys => Ui.Format("tools.toolKey", keys)),
                    tool.Groups.Select(group => Create(group, builder)).ToList(),
                    result.Keys,
                    Switch: result.Target);
            })
            .ToList();
    }

    /// <summary>이름에 찾는 글자가 들어 있는 도구, 그룹, 서브툴과 그 위의 줄만 남긴다(FR-027, ui-ux FR-042).</summary>
    public static List<ToolTreeItem> Filter(IReadOnlyList<ToolTreeItem> items, string text) =>
    [
        .. items
            .Select(item => item.SubToolUuid is null ? item with { Children = Filter(item.Children, text) } : item)
            .Where(item => item.Children.Count > 0 || item.Name.Contains(text, StringComparison.CurrentCultureIgnoreCase)),
    ];

    private static ToolTreeItem Create(SubToolGroup group, KeySequenceBuilder builder)
    {
        var (start, problem) = builder.FindBase(group);
        var result = builder.BuildSwitch(new SwitchTarget(SwitchKind.Group, group.Uuid))!;
        var baseText = start is null ? problem : Ui.Format("tools.baseInfo", start.Index + 1, start.SubTool.Name, start.Key.Name);
        var keyText = DescribeKey(result, keys => Ui.Format("tools.groupKey", keys));
        return new ToolTreeItem(
            group.Name,
            keyText == "" ? baseText : Ui.Format("tools.detailJoin", baseText, keyText),
            group.SubTools.Select(subTool => Create(subTool, builder.Build(subTool.Uuid))).ToList(),
            result.Keys,
            Switch: result.Target);
    }

    /// <summary>단축키가 없으면 빈 문자열, 보낼 수 있으면 그 키와 겹침 안내, 아니면 이유.</summary>
    private static string DescribeKey(SwitchResult result, Func<string, string> describe) =>
        !result.HasKey ? ""
        : result.Keys is not { } keys ? result.Problem
        : result.SharedNotice == "" ? describe(keys.KeysText)
        : Ui.Format("tools.detailJoin", describe(keys.KeysText), result.SharedNotice);

    private static ToolTreeItem Create(SubTool subTool, SequenceResult result) => new(
        subTool.Name,
        result.Keys?.KeysText ?? result.Problem,
        [],
        result.Keys,
        subTool.Uuid);
}

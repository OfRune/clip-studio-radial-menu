using PaletteNudge.Relay;
using PaletteNudge.Strings;

namespace PaletteNudge.Tools;

/// <summary>도구 목록의 한 줄.</summary>
/// <param name="Detail">이름 옆에 보일 내용. 그룹은 기준 서브툴, 서브툴은 키 순서다. 쓸 수 없으면 그 이유다.</param>
/// <param name="Keys">서브툴을 고르는 키 순서. 서브툴이 아니거나 만들 수 없으면 null.</param>
/// <param name="SubToolUuid">서브툴의 고유 ID. 서브툴이 아니면 null.</param>
/// <param name="IsExpanded">처음부터 펼쳐 보일지.</param>
internal sealed record ToolTreeItem(
    string Name,
    string Detail,
    IReadOnlyList<ToolTreeItem> Children,
    KeySequence? Keys = null,
    string? SubToolUuid = null,
    bool IsExpanded = false)
{
    /// <summary>화면 읽기 프로그램에 알릴 이름.</summary>
    public string FullText => Detail == "" ? Name : $"{Name}, {Detail}";

    public static List<ToolTreeItem> CreateAll(ToolReadResult read, IReadOnlySet<string>? menuKeys)
    {
        var builder = new KeySequenceBuilder(read, menuKeys);
        return read.Tools
            .Select(tool => new ToolTreeItem(tool.Name, "", tool.Groups.Select(group => Create(group, builder)).ToList()))
            .ToList();
    }

    /// <summary>이름에 찾는 글자가 들어 있는 서브툴과 그 위의 도구, 그룹만 펼쳐서 남긴다(FR-027).</summary>
    public static List<ToolTreeItem> Filter(IReadOnlyList<ToolTreeItem> items, string text) =>
    [
        .. items
            .Select(item => item.SubToolUuid is null ? item with { Children = Filter(item.Children, text), IsExpanded = true } : item)
            .Where(item => item.SubToolUuid is null ? item.Children.Count > 0 : item.Name.Contains(text, StringComparison.CurrentCultureIgnoreCase)),
    ];

    private static ToolTreeItem Create(SubToolGroup group, KeySequenceBuilder builder)
    {
        var (start, problem) = builder.FindBase(group);
        return new ToolTreeItem(
            group.Name,
            start is null ? problem : Ui.Format("tools.baseInfo", start.Index + 1, start.SubTool.Name, start.Key.Name),
            group.SubTools.Select(subTool => Create(subTool, builder.Build(subTool.Uuid))).ToList());
    }

    private static ToolTreeItem Create(SubTool subTool, SequenceResult result) => new(
        subTool.Name,
        result.Keys?.KeysText ?? result.Problem,
        [],
        result.Keys,
        subTool.Uuid);
}

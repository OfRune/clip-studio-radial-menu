using PaletteNudge.Relay;

namespace PaletteNudge.Tools;

/// <summary>도구 목록의 한 줄.</summary>
/// <param name="Detail">이름 옆에 보일 내용. 그룹은 기준 서브툴, 서브툴은 키 순서다. 쓸 수 없으면 그 이유다.</param>
/// <param name="Keys">서브툴을 고르는 키 순서. 서브툴이 아니거나 만들 수 없으면 null.</param>
internal sealed record ToolTreeItem(string Name, string Detail, IReadOnlyList<ToolTreeItem> Children, KeySequence? Keys = null)
{
    /// <summary>화면 읽기 프로그램에 알릴 이름.</summary>
    public string FullText => Detail == "" ? Name : $"{Name}, {Detail}";

    public static List<ToolTreeItem> CreateAll(IReadOnlyList<Tool> tools, IReadOnlySet<string>? menuKeys)
    {
        var builder = new KeySequenceBuilder(tools, menuKeys);
        return tools
            .Select(tool => new ToolTreeItem(tool.Name, "", tool.Groups.Select(group => Create(group, builder)).ToList()))
            .ToList();
    }

    private static ToolTreeItem Create(SubToolGroup group, KeySequenceBuilder builder)
    {
        var (start, problem) = builder.FindBase(group);
        return new ToolTreeItem(
            group.Name,
            start is null ? problem : $"기준 {start.Index + 1}번째 {start.SubTool.Name}, 키 {start.Key.Text}",
            group.SubTools.Select(subTool => Create(subTool, builder.Build(subTool.Uuid))).ToList());
    }

    private static ToolTreeItem Create(SubTool subTool, SequenceResult result) => new(
        subTool.Name,
        result switch
        {
            { Keys: null } => result.Problem,
            { Base.Key.IsConfirmed: false } => $"{result.Keys.KeysText} (추정)",
            _ => result.Keys.KeysText,
        },
        [],
        result.Keys);
}

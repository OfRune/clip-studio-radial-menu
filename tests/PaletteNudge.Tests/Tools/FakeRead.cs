using PaletteNudge.Tools;

namespace PaletteNudge.Tests.Tools;

/// <summary>시험용 읽기 결과.</summary>
internal static class FakeRead
{
    /// <param name="hiddenKeys">목록에 없는 숨긴 서브툴이 쓰는 키.</param>
    public static ToolReadResult Of(SubToolGroup[] groups, params int[] hiddenKeys) => new(
        [new Tool("T", "도구", groups)],
        HasBrokenLinks: false,
        groups.SelectMany(group => group.SubTools).Select(subTool => subTool.ShortcutKey).Concat(hiddenKeys).Where(key => key != 0).ToList());
}

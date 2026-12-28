using PaletteNudge.Strings;

namespace PaletteNudge.Tools;

/// <summary>
/// 정한 그룹마다 기준 서브툴과 기준 키를 정한다(FR-031). 쓸 수 있는 단축키가 이미 있으면 그대로 쓰고, 없으면 F13~F24, F9~F12를 지정한다.
/// 파일은 바꾸지 않는다.
/// </summary>
internal static class BaseKeyPlanner
{
    /// <param name="menuKeys">메뉴 명령과 자동 동작이 수정키 없이 쓰는 키의 이름. 읽지 못했으면 null.</param>
    /// <param name="groupUuids">계획할 그룹의 고유 ID. 이 순서로 키를 나눠 주고, 계획도 이 순서다. CSP에 없는 그룹은 건너뛴다.</param>
    /// <param name="appKeys">앱이 바로 실행 키와 세트 키로 받는 가상 키 코드. 없으면 null.</param>
    public static BaseKeyPlan Plan(
        ToolReadResult read, IReadOnlySet<string>? menuKeys, IReadOnlyList<string> groupUuids, IReadOnlySet<int>? appKeys = null)
    {
        if (read.HasBrokenLinks)
        {
            return new BaseKeyPlan([], Ui.Get("plan.partialRead"));
        }

        if (menuKeys is null)
        {
            return new BaseKeyPlan([], Ui.Get("plan.menuNotRead"));
        }

        var builder = new KeySequenceBuilder(read, menuKeys, appKeys);
        var freeKeys = new Queue<BaseKey>(KeyValueTable.BaseKeys
            .Where(key => !read.UsedKeys.Contains(key.CspValue) && !menuKeys.Contains(key.Name)
                && appKeys?.Contains(key.VirtualKey) != true));
        var groups = read.Tools
            .SelectMany(tool => tool.Groups.Select(group => (tool, group)))
            .DistinctBy(item => item.group.Uuid)
            .ToDictionary(item => item.group.Uuid);
        var items = groupUuids
            .Distinct()
            .Where(groups.ContainsKey)
            .Select(uuid => groups[uuid])
            .Select(item =>
            {
                var (start, problem) = FindOrAssign(item.group, builder, freeKeys);
                return new BaseKeyPlanItem(item.tool.Name, item.group, start, problem);
            })
            .ToList();
        return new BaseKeyPlan(items, "") { AppKeys = appKeys };
    }

    private static BaseResult FindOrAssign(SubToolGroup group, KeySequenceBuilder builder, Queue<BaseKey> freeKeys)
    {
        if (group.SubTools.Count == 0)
        {
            return new BaseResult(null, Ui.Get("plan.noSubTool"));
        }

        if (!builder.NeedsNewKey(group))
        {
            return builder.FindBase(group);
        }

        if (!freeKeys.TryDequeue(out var key))
        {
            return new BaseResult(null, Ui.Get("plan.noFreeKey"));
        }

        // 단축키가 없는 서브툴 중 가장 앞의 것에 지정한다. 모두 단축키가 있으면 맨 앞 서브툴의 키를 바꾸고 확인 화면에서 알린다
        var index = Math.Max(0, group.SubTools.ToList().FindIndex(subTool => subTool.ShortcutKey == 0));
        return new BaseResult(new BaseSubTool(group.SubTools[index], index, key), "");
    }
}

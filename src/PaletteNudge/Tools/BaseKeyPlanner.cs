using PaletteNudge.Strings;

namespace PaletteNudge.Tools;

/// <summary>정한 그룹마다 기준 서브툴과 지정할 키(F13~F24)를 정한다(FR-031). 파일은 바꾸지 않는다.</summary>
internal static class BaseKeyPlanner
{
    /// <summary>기준 키로 지정할 수 있는 그룹 수.</summary>
    public static int MaxGroups => KeyValueTable.BaseKeys.Count;

    /// <param name="menuKeys">메뉴 명령과 자동 동작이 수정키 없이 쓰는 키의 이름. 읽지 못했으면 null.</param>
    /// <param name="groupUuids">계획할 그룹의 고유 ID. 이 순서로 키를 나눠 주고, 계획도 이 순서다. CSP에 없는 그룹은 건너뛴다.</param>
    public static BaseKeyPlan Plan(ToolReadResult read, IReadOnlySet<string>? menuKeys, IReadOnlyList<string> groupUuids)
    {
        if (groupUuids.Count > MaxGroups)
        {
            return new BaseKeyPlan([], Ui.Format("plan.tooMany", MaxGroups));
        }

        if (read.HasBrokenLinks)
        {
            return new BaseKeyPlan([], Ui.Get("plan.partialRead"));
        }

        if (menuKeys is null)
        {
            return new BaseKeyPlan([], Ui.Get("plan.menuNotRead"));
        }

        var builder = new KeySequenceBuilder(read, menuKeys);
        var freeKeys = new Queue<BaseKey>(KeyValueTable.BaseKeys
            .Where(key => !read.UsedKeys.Contains(key.CspValue) && !menuKeys.Contains(key.Name)));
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
        return new BaseKeyPlan(items, "");
    }

    private static BaseResult FindOrAssign(SubToolGroup group, KeySequenceBuilder builder, Queue<BaseKey> freeKeys)
    {
        // 기준 키가 다른 곳과 겹쳐 쓸 수 없을 때도 새로 지정하지 않는다. 겹치는 키가 그대로 남아 기준이 정해지지 않는다
        if (group.SubTools.Any(subTool => KeyValueTable.FindBaseKey(subTool.ShortcutKey) is not null))
        {
            return builder.FindBase(group);
        }

        if (group.SubTools.Count == 0)
        {
            return new BaseResult(null, Ui.Get("plan.noSubTool"));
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

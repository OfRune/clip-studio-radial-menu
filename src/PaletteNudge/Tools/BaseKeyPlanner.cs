namespace PaletteNudge.Tools;

/// <summary>사용자가 고른 그룹마다 기준 서브툴과 지정할 숫자 키를 정한다(FR-031). 파일은 바꾸지 않는다.</summary>
internal static class BaseKeyPlanner
{
    /// <summary>숫자 키 1~0으로 지정할 수 있는 그룹 수.</summary>
    public const int MaxGroups = 10;

    /// <param name="menuKeys">메뉴 명령과 자동 동작이 수정키 없이 쓰는 키의 이름. 읽지 못했으면 null.</param>
    /// <param name="groupUuids">사용자가 고른 그룹의 고유 ID.</param>
    public static BaseKeyPlan Plan(ToolReadResult read, IReadOnlySet<string>? menuKeys, IReadOnlySet<string> groupUuids)
    {
        if (groupUuids.Count > MaxGroups)
        {
            return new BaseKeyPlan([], $"그룹은 {MaxGroups}개까지 고를 수 있습니다");
        }

        if (read.HasBrokenLinks)
        {
            return new BaseKeyPlan([], "도구 정보의 일부를 읽지 못해 기준 키를 지정할 수 없습니다");
        }

        if (menuKeys is null)
        {
            return new BaseKeyPlan([], "CSP의 메뉴 단축키를 읽지 못해, 쓰이지 않는 숫자 키를 고를 수 없습니다");
        }

        var builder = new KeySequenceBuilder(read.Tools, menuKeys);
        var freeKeys = new Queue<DigitKey>(KeyValueTable.DigitsToAssign
            .Where(key => !read.UsedKeys.Contains(key.CspValue) && !menuKeys.Contains($"{key.Digit}")));
        var items = read.Tools
            .SelectMany(tool => tool.Groups
                .Where(group => groupUuids.Contains(group.Uuid))
                .Select(group => (tool, group)))
            .Select(item =>
            {
                var (start, problem) = FindOrAssign(item.group, builder, freeKeys);
                return new BaseKeyPlanItem(item.tool.Name, item.group, start, problem);
            })
            .ToList();
        return new BaseKeyPlan(items, "");
    }

    private static BaseResult FindOrAssign(SubToolGroup group, KeySequenceBuilder builder, Queue<DigitKey> freeKeys)
    {
        // 숫자 키가 다른 곳과 겹쳐 쓸 수 없을 때도 새로 지정하지 않는다. 겹치는 키가 그대로 남아 기준이 정해지지 않는다
        if (group.SubTools.Any(subTool => KeyValueTable.FindDigit(subTool.ShortcutKey) is not null))
        {
            return builder.FindBase(group);
        }

        if (group.SubTools.Count == 0)
        {
            return new BaseResult(null, "서브툴이 없음");
        }

        if (!freeKeys.TryDequeue(out var key))
        {
            return new BaseResult(null, "쓰이지 않는 숫자 키가 없음");
        }

        // 단축키가 없는 서브툴 중 가장 앞의 것에 지정한다. 모두 단축키가 있으면 맨 앞 서브툴의 키를 바꾸고 확인 화면에서 알린다
        var index = Math.Max(0, group.SubTools.ToList().FindIndex(subTool => subTool.ShortcutKey == 0));
        return new BaseResult(new BaseSubTool(group.SubTools[index], index, key), "");
    }
}

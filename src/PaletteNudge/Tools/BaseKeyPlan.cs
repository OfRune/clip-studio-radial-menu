namespace PaletteNudge.Tools;

/// <summary>고른 그룹에 기준 키를 어떻게 지정할지 정한 계획(FR-031). 파일은 아직 바뀌지 않았다.</summary>
/// <param name="Items">고른 그룹마다 하나씩, CSP에 보이는 순서.</param>
/// <param name="Problem">계획을 세울 수 없는 이유. 세웠으면 빈 문자열.</param>
internal sealed record BaseKeyPlan(IReadOnlyList<BaseKeyPlanItem> Items, string Problem)
{
    /// <summary>함께 지정할 화면색 추출 단축키. 기준 키만 지정하는 계획이면 null.</summary>
    public ColorPickKey? ColorKey { get; init; }

    /// <summary>계획할 때 앱이 바로 실행 키와 세트 키로 받던 가상 키 코드. 고치기 전에 같은 조건으로 다시 계획하는 데 쓴다. 없으면 null.</summary>
    public IReadOnlySet<int>? AppKeys { get; init; }

    public bool HasChanges => Problem == "" && (Items.Any(item => item.IsChange) || ColorKey is { IsChange: true });

    /// <summary>사용자가 확인한 계획과 내용이 같은지. 목표까지의 키 순서가 달라지는 서브툴의 순서도 비교한다.</summary>
    public bool IsSameAs(BaseKeyPlan other) =>
        Problem == other.Problem
        && ColorKey == other.ColorKey
        && Items.Count == other.Items.Count
        && Items.Zip(other.Items).All(pair => pair.First.IsSameAs(pair.Second));
}

/// <param name="Base">계획대로 했을 때의 기준 서브툴. 정할 수 없으면 null.</param>
/// <param name="Problem">기준 서브툴을 정할 수 없는 이유. 정했으면 빈 문자열.</param>
internal sealed record BaseKeyPlanItem(string ToolName, SubToolGroup Group, BaseSubTool? Base, string Problem)
{
    /// <summary>키를 새로 지정하는지. 이미 쓸 수 있는 기준 키가 있으면 지정하지 않는다.</summary>
    public bool IsChange => Base is { } start && start.SubTool.ShortcutKey != start.Key.CspValue;

    /// <summary>새 키를 지정하면 없어지는 기존 키의 이름. 없어지는 키가 없으면 빈 문자열.</summary>
    public string ReplacedKey =>
        IsChange && Base is { SubTool.ShortcutKey: not 0 } start ? KeyValueTable.NameOf(start.SubTool.ShortcutKey) : "";

    public bool IsSameAs(BaseKeyPlanItem other) =>
        (ToolName, Group.Uuid, Group.Name, Base, Problem) == (other.ToolName, other.Group.Uuid, other.Group.Name, other.Base, other.Problem)
        && Group.SubTools.SequenceEqual(other.Group.SubTools);
}

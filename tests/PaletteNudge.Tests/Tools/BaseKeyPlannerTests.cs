using PaletteNudge.Tools;

namespace PaletteNudge.Tests.Tools;

public class BaseKeyPlannerTests
{
    private const int LetterA = 1;
    private const int LetterB = 2;
    private const int Key1 = 28;
    private const int Key3 = 30;

    [Fact]
    public void 이미_숫자_키가_있으면_그대로_쓴다()
    {
        var item = Assert.Single(Plan([Group("g", 0, Key1)]).Items);

        Assert.Equal((1, 1), (item.Base?.Index, item.Base?.Key.Digit));
        Assert.False(item.IsChange);
        Assert.Equal("", item.ReplacedKey);
    }

    [Fact]
    public void 숫자_키가_없으면_단축키가_없는_맨_앞_서브툴에_지정한다()
    {
        var item = Assert.Single(Plan([Group("g", LetterA, 0, 0)]).Items);

        Assert.Equal((1, 1), (item.Base?.Index, item.Base?.Key.Digit));
        Assert.True(item.IsChange);
        Assert.Equal("", item.ReplacedKey);
    }

    [Fact]
    public void 모두_단축키가_있으면_맨_앞_서브툴의_키를_바꾸고_알린다()
    {
        var item = Assert.Single(Plan([Group("g", LetterB, LetterA)]).Items);

        Assert.Equal(0, item.Base?.Index);
        Assert.Equal("B", item.ReplacedKey);
    }

    [Fact]
    public void 서브툴이나_메뉴가_쓰지_않는_숫자를_1부터_고르고_0은_마지막에_쓴다()
    {
        // 1은 고르지 않은 그룹이, 3은 숨긴 서브툴이, 5는 메뉴가 쓴다
        var groups = Enumerable.Range(0, 8).Select(index => Group($"g{index}", 0)).Append(Group("고르지 않음", Key1)).ToArray();
        var selected = groups.SkipLast(1).Select(group => group.Uuid).ToHashSet();

        var plan = BaseKeyPlanner.Plan(Read(groups, Key3), new HashSet<string> { "5", "F1" }, selected);

        Assert.Equal([2, 4, 6, 7, 8, 9, 0, null], plan.Items.Select(item => item.Base?.Key.Digit));
        Assert.Equal("쓰이지 않는 숫자 키가 없음", plan.Items[^1].Problem);
        Assert.False(plan.Items[^1].IsChange);
    }

    [Fact]
    public void 있는_숫자_키가_겹치면_새로_지정하지_않고_이유를_알린다()
    {
        var plan = Plan([Group("a", 0, Key1), Group("b", Key1), Group("c", 0)]);

        Assert.All(plan.Items.Take(2), item => Assert.Contains("겹침", item.Problem));
        Assert.All(plan.Items.Take(2), item => Assert.Null(item.Base));
        Assert.Equal(2, plan.Items[2].Base?.Key.Digit);
    }

    [Fact]
    public void 서브툴이_없는_그룹은_키를_쓰지_않는다()
    {
        var plan = Plan([Group("a"), Group("b", 0)]);

        Assert.Equal("서브툴이 없음", plan.Items[0].Problem);
        Assert.Equal(1, plan.Items[1].Base?.Key.Digit);
    }

    [Fact]
    public void 열_개를_넘게_고르면_계획하지_않는다()
    {
        var groups = Enumerable.Range(0, 11).Select(index => Group($"g{index}", 0)).ToArray();

        Assert.Contains("10개까지", Plan(groups).Problem);
        Assert.Equal("", Plan(groups[..10]).Problem);
    }

    [Fact]
    public void 쓰는_키를_모두_알_수_없으면_계획하지_않는다()
    {
        SubToolGroup[] groups = [Group("g", 0)];
        var read = Read(groups);

        Assert.Contains("메뉴 단축키", BaseKeyPlanner.Plan(read, menuKeys: null, new HashSet<string> { "g" }).Problem);
        Assert.Contains(
            "도구 정보",
            BaseKeyPlanner.Plan(read with { HasBrokenLinks = true }, new HashSet<string>(), new HashSet<string> { "g" }).Problem);
    }

    [Fact]
    public void 다시_계산한_계획이_확인한_내용과_같은지_비교한다()
    {
        var confirmed = Plan([Group("g", LetterA, 0, 0)]);

        Assert.True(confirmed.IsSameAs(Plan([Group("g", LetterA, 0, 0)])));
        // 기준은 그대로여도 서브툴이 늘면 목표까지의 키 순서가 바뀐다
        Assert.False(confirmed.IsSameAs(Plan([Group("g", LetterA, 0, 0, 0)])));
        Assert.False(confirmed.IsSameAs(Plan([Group("g", 0, 0, 0)])));
        Assert.False(confirmed.IsSameAs(Plan([])));
        Assert.False(confirmed.IsSameAs(confirmed with { Problem = "문제" }));
    }

    private static SubToolGroup Group(string uuid, params int[] keys) =>
        new(uuid, uuid, keys.Select((key, index) => new SubTool($"{uuid}{index}", $"{uuid}{index}", key)).ToList());

    private static ToolReadResult Read(SubToolGroup[] groups, params int[] hiddenKeys) => new(
        [new Tool("T", "도구", groups)],
        HasBrokenLinks: false,
        groups.SelectMany(group => group.SubTools).Select(subTool => subTool.ShortcutKey).Concat(hiddenKeys).Where(key => key != 0).ToHashSet());

    private static BaseKeyPlan Plan(SubToolGroup[] groups) =>
        BaseKeyPlanner.Plan(Read(groups), new HashSet<string>(), groups.Select(group => group.Uuid).ToHashSet());
}

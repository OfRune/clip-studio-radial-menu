using PaletteNudge.Tools;

namespace PaletteNudge.Tests.Tools;

public class BaseKeyPlannerTests
{
    private const int LetterA = 1;
    private const int LetterB = 2;
    private const int Digit1 = 28;
    private const int F13 = 49;
    private const int F15 = 51;

    [Fact]
    public void 이미_기준_키가_있으면_그대로_쓴다()
    {
        var item = Assert.Single(Plan([Group("g", 0, F13)]).Items);

        Assert.Equal((1, "F13"), (item.Base?.Index, item.Base?.Key.Name));
        Assert.False(item.IsChange);
        Assert.Equal("", item.ReplacedKey);
    }

    [Fact]
    public void 쓸_수_있는_단축키가_없으면_단축키가_없는_맨_앞_서브툴에_지정한다()
    {
        var item = Assert.Single(Plan([Group("g", LetterA, 0, 0)], "A").Items);

        Assert.Equal((1, "F13"), (item.Base?.Index, item.Base?.Key.Name));
        Assert.True(item.IsChange);
        Assert.Equal("", item.ReplacedKey);
    }

    [Fact]
    public void 모두_단축키가_있는데_쓸_수_없으면_맨_앞_서브툴의_키를_바꾸고_알린다()
    {
        var item = Assert.Single(Plan([Group("g", LetterB, LetterA)], "A", "B").Items);

        Assert.Equal(0, item.Base?.Index);
        Assert.Equal("B", item.ReplacedKey);
    }

    [Fact]
    public void 숫자_1만_있는_펜_그룹은_F13을_지정하지_않고_1을_기준_키로_쓴다()
    {
        var item = Assert.Single(Plan([Group("펜", 0, 0, 0, 0, 0, 0, Digit1)]).Items);

        Assert.Equal((6, "1"), (item.Base?.Index, item.Base?.Key.Name));
        Assert.False(item.IsChange);
        Assert.Equal("", item.ReplacedKey);
    }

    [Fact]
    public void 기존_단축키가_앱이_받는_키와_같으면_빈_서브툴에_F13을_지정한다()
    {
        SubToolGroup[] groups = [Group("g", Digit1, 0)];

        var plan = BaseKeyPlanner.Plan(FakeRead.Of(groups), new HashSet<string>(), ["g"], new HashSet<int> { '1' });

        Assert.Equal((1, "F13"), (plan.Items[0].Base?.Index, plan.Items[0].Base?.Key.Name));
        Assert.Equal<int>(['1'], plan.AppKeys!);
    }

    [Fact]
    public void 새로_지정할_키도_앱이_받는_키는_고르지_않는다()
    {
        SubToolGroup[] groups = [Group("a", 0), Group("b", 0)];

        var plan = BaseKeyPlanner.Plan(FakeRead.Of(groups), new HashSet<string>(), ["a", "b"], new HashSet<int> { 0x7C, 0x7E });

        Assert.Equal(["F14", "F16"], plan.Items.Select(item => item.Base?.Key.Name));
    }

    [Fact]
    public void 겹치는_F13이_있어도_쓸_수_있는_다른_단축키가_있으면_그것을_쓴다()
    {
        var plan = Plan([Group("a", F13, LetterA), Group("b", F13)]);

        Assert.Equal((1, "A"), (plan.Items[0].Base?.Index, plan.Items[0].Base?.Key.Name));
        Assert.Contains("겹침", plan.Items[1].Problem);
    }

    [Fact]
    public void 서브툴이나_메뉴가_쓰지_않는_키를_F13부터_고르고_F24_다음에는_F9부터_고른다()
    {
        // F13은 고르지 않은 그룹이, F15는 숨긴 서브툴이, F17과 F10은 메뉴가 쓴다
        var groups = Enumerable.Range(0, 13).Select(index => Group($"g{index}", 0)).Append(Group("고르지 않음", F13)).ToArray();
        var selected = groups.SkipLast(1).Select(group => group.Uuid).ToList();

        var plan = BaseKeyPlanner.Plan(FakeRead.Of(groups, F15), new HashSet<string> { "F17", "F10", "F1", "1" }, selected);

        Assert.Equal(
            ["F14", "F16", "F18", "F19", "F20", "F21", "F22", "F23", "F24", "F9", "F11", "F12", null],
            plan.Items.Select(item => item.Base?.Key.Name));
        Assert.Equal("쓰이지 않는 기준 키(F13~F24, F9~F12)가 없음", plan.Items[^1].Problem);
        Assert.False(plan.Items[^1].IsChange);
    }

    [Fact]
    public void 넘긴_그룹_순서대로_키를_나눠_주고_같은_그룹은_한_번만_계획한다()
    {
        SubToolGroup[] groups = [Group("a", 0), Group("b", 0), Group("c", 0)];

        var plan = BaseKeyPlanner.Plan(FakeRead.Of(groups), new HashSet<string>(), ["c", "없는 그룹", "a", "c"]);

        Assert.Equal([("c", "F13"), ("a", "F14")], plan.Items.Select(item => (item.Group.Uuid, item.Base?.Key.Name)));
    }

    [Fact]
    public void 있는_기준_키가_겹치면_새로_지정하지_않고_이유를_알린다()
    {
        var plan = Plan([Group("a", 0, F13), Group("b", F13), Group("c", 0)]);

        Assert.All(plan.Items.Take(2), item => Assert.Contains("겹침", item.Problem));
        Assert.All(plan.Items.Take(2), item => Assert.Null(item.Base));
        Assert.Equal("F14", plan.Items[2].Base?.Key.Name);
    }

    [Fact]
    public void 있는_기준_키가_숨긴_서브툴과_겹쳐도_쓰지_않는다()
    {
        var plan = BaseKeyPlanner.Plan(FakeRead.Of([Group("a", F13)], F13), new HashSet<string>(), ["a"]);

        Assert.Contains("겹침", Assert.Single(plan.Items).Problem);
    }

    [Fact]
    public void 서브툴이_없는_그룹은_키를_쓰지_않는다()
    {
        var plan = Plan([Group("a"), Group("b", 0)]);

        Assert.Equal("서브툴이 없음", plan.Items[0].Problem);
        Assert.Equal("F13", plan.Items[1].Base?.Key.Name);
    }

    [Fact]
    public void 쓰는_키를_모두_알_수_없으면_계획하지_않는다()
    {
        SubToolGroup[] groups = [Group("g", 0)];
        var read = FakeRead.Of(groups);

        Assert.Contains("메뉴 단축키", BaseKeyPlanner.Plan(read, menuKeys: null, ["g"]).Problem);
        Assert.Contains(
            "도구 정보",
            BaseKeyPlanner.Plan(read with { HasBrokenLinks = true }, new HashSet<string>(), ["g"]).Problem);
    }

    [Fact]
    public void 다시_계산한_계획이_확인한_내용과_같은지_비교한다()
    {
        var confirmed = Plan([Group("g", LetterA, 0, 0)]);

        Assert.True(confirmed.IsSameAs(Plan([Group("g", LetterA, 0, 0)])));
        // 기준은 그대로여도 서브툴이 늘면 목표까지의 키 순서가 바뀐다
        Assert.False(confirmed.IsSameAs(Plan([Group("g", LetterA, 0, 0, 0)])));
        Assert.False(confirmed.IsSameAs(Plan([Group("g", 0, LetterA, 0)])));
        Assert.False(confirmed.IsSameAs(Plan([])));
        Assert.False(confirmed.IsSameAs(confirmed with { Problem = "문제" }));
    }

    private static SubToolGroup Group(string uuid, params int[] keys) =>
        new(uuid, uuid, keys.Select((key, index) => new SubTool($"{uuid}{index}", $"{uuid}{index}", key)).ToList());

    private static BaseKeyPlan Plan(SubToolGroup[] groups, params string[] menuKeys) =>
        BaseKeyPlanner.Plan(FakeRead.Of(groups), menuKeys.ToHashSet(), groups.Select(group => group.Uuid).ToList());
}

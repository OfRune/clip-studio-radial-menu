using PaletteNudge.Setup;
using PaletteNudge.Tests.Tools;
using PaletteNudge.Tools;

namespace PaletteNudge.Tests.Setup;

public class AutoGroupPlannerTests
{
    private const int F13 = 49;
    private const int LetterA = 1;

    private static readonly IReadOnlyList<string> Auto = AutoGroupTable.GroupUuids;

    [Fact]
    public void 자동_등록_그룹은_열_개이고_서로_다르다()
    {
        Assert.Equal(10, Auto.Count);
        Assert.Equal(10, Auto.Distinct().Count());
        Assert.All(Auto, uuid => Assert.Matches("^[0-9A-F]{32}$", uuid));
    }

    [Fact]
    public void CSP에_있는_자동_등록_그룹만_우선순위대로_계획하고_다른_그룹은_넣지_않는다()
    {
        // CSP 순서는 마커, 다른 그룹, 지우개, 펜이고 연필 등 나머지 일곱 그룹은 없다
        SubToolGroup[] groups = [Group(Auto[9], 0), Group("다른 그룹", 0), Group(Auto[2], 0), Group(Auto[0], 0)];

        var plan = AutoGroupPlanner.Plan(FakeRead.Of(groups), new HashSet<string>());

        Assert.Equal("", plan.Problem);
        Assert.Equal([Auto[0], Auto[2], Auto[9]], plan.Items.Select(item => item.Group.Uuid));
        Assert.Equal(["F13", "F14", "F15"], plan.Items.Select(item => item.Base?.Key.Name));
    }

    [Fact]
    public void 이미_F13에서_F24가_있는_그룹은_그_키를_쓰고_다른_그룹은_남은_키를_받는다()
    {
        SubToolGroup[] groups = [Group(Auto[0], 0, 0), Group(Auto[1], 0, F13 + 1)];

        var plan = AutoGroupPlanner.Plan(FakeRead.Of(groups), new HashSet<string>());

        Assert.Equal(("F13", true), (plan.Items[0].Base?.Key.Name, plan.Items[0].IsChange));
        Assert.Equal(("F14", 1, false), (plan.Items[1].Base?.Key.Name, plan.Items[1].Base?.Index, plan.Items[1].IsChange));
    }

    [Fact]
    public void 키가_모자라면_우선순위가_앞선_그룹부터_받고_못_받은_그룹은_이유를_적는다()
    {
        // 자동 등록이 아닌 그룹과 메뉴가 기준 키 16개 중 열세 개를 써서 F22, F23, F24만 남는다
        var others = Enumerable.Range(0, 6).Select(index => Group($"다른{index}", F13 + index)).ToArray();
        SubToolGroup[] groups = [.. Auto.Reverse().Select(uuid => Group(uuid, 0)), .. others];
        var menuKeys = new HashSet<string> { "F19", "F20", "F21", "F9", "F10", "F11", "F12" };

        var plan = AutoGroupPlanner.Plan(FakeRead.Of(groups), menuKeys);

        Assert.Equal(Auto, plan.Items.Select(item => item.Group.Uuid));
        Assert.Equal(["F22", "F23", "F24"], plan.Items.Take(3).Select(item => item.Base?.Key.Name));
        Assert.All(plan.Items.Skip(3), item => Assert.Equal(("쓰이지 않는 기준 키(F13~F24, F9~F12)가 없음", null), (item.Problem, item.Base)));
    }

    [Fact]
    public void 쓸_수_있는_단축키가_있는_자동_등록_그룹은_그_키를_쓰고_F13부터는_다른_그룹이_받는다()
    {
        SubToolGroup[] groups = [Group(Auto[0], 0, LetterA), Group(Auto[1], 0)];

        var plan = AutoGroupPlanner.Plan(FakeRead.Of(groups), new HashSet<string>());

        Assert.Equal([("A", 1, false), ("F13", 0, true)], plan.Items.Select(item => (item.Base!.Key.Name, item.Base.Index, item.IsChange)));
    }

    [Fact]
    public void 빈_서브툴도_쓸_수_있는_단축키도_없는_자동_등록_그룹은_맨_앞_서브툴의_키가_바뀐다고_알린다()
    {
        var item = Assert.Single(AutoGroupPlanner.Plan(FakeRead.Of([Group(Auto[0], LetterA)]), new HashSet<string> { "A" }).Items);

        Assert.Equal(("F13", "A"), (item.Base?.Key.Name, item.ReplacedKey));
    }

    [Fact]
    public void 자동_등록_그룹이_하나도_없으면_빈_계획이다()
    {
        var plan = AutoGroupPlanner.Plan(FakeRead.Of([Group("다른 그룹", 0)]), new HashSet<string>());

        Assert.Equal("", plan.Problem);
        Assert.Empty(plan.Items);
    }

    internal static SubToolGroup Group(string uuid, params int[] keys) =>
        new(uuid, uuid, keys.Select((key, index) => new SubTool($"{uuid}-{index}", $"{uuid}-{index}", key)).ToList());
}

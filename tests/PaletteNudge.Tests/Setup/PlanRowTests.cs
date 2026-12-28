using PaletteNudge.Setup;
using PaletteNudge.Tests.Tools;
using PaletteNudge.Tools;

namespace PaletteNudge.Tests.Setup;

public class PlanRowTests
{
    private const int F9 = 45;

    [Fact]
    public void F13에서_F24를_모두_쓰면_F9를_지정하고_직접_누를_수_있는_키라고_알린다()
    {
        SubToolGroup[] groups = [new("g", "그룹", [new SubTool("a", "a", 0)])];
        // 숨긴 서브툴이 F13~F24를 모두 쓴다
        var read = FakeRead.Of(groups, [.. Enumerable.Range(49, 12)]);

        var row = PlanRow.Create(Assert.Single(BaseKeyPlanner.Plan(read, new HashSet<string>(), ["g"]).Items), SubToolStepKeys.Default);

        Assert.Equal("1번째 a에 F9 지정", row.Summary);
        Assert.Equal("F9은(는) 키보드에 있는 키라서, CSP에서 실수로 누르면 서브툴이 바뀔 수 있습니다", row.Notice);
    }

    [Fact]
    public void 이미_있는_F9를_그대로_쓰거나_F13을_지정하면_알리지_않는다()
    {
        SubToolGroup[] groups = [new("g", "그룹", [new SubTool("a", "a", F9)]), new("h", "그룹2", [new SubTool("b", "b", 0)])];

        var rows = BaseKeyPlanner.Plan(FakeRead.Of(groups), new HashSet<string>(), ["g", "h"]).Items.Select(item => PlanRow.Create(item, SubToolStepKeys.Default)).ToList();

        Assert.Equal(["1번째 a에 이미 F9이 있어 그대로 씀", "1번째 b에 F13 지정"], rows.Select(row => row.Summary));
        Assert.All(rows, row => Assert.Equal("", row.Notice));
    }
}

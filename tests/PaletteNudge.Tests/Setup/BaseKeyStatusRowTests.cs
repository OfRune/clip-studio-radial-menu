using PaletteNudge.Setup;
using PaletteNudge.Tests.Tools;
using PaletteNudge.Tools;
using static PaletteNudge.Tests.Setup.AutoGroupPlannerTests;

namespace PaletteNudge.Tests.Setup;

public class BaseKeyStatusRowTests
{
    private const int F13 = 49;
    private const int F14 = 50;

    private static readonly IReadOnlyList<string> Auto = AutoGroupTable.GroupUuids;

    [Fact]
    public void 자동_등록_그룹을_우선순위대로_보이고_기준_키가_있는_다른_그룹을_뒤에_붙인다()
    {
        SubToolGroup[] groups = [Group("다른 그룹", 0, F14), Group("키 없는 그룹", 0), Group(Auto[1], 0), Group(Auto[0], F13)];

        var rows = BaseKeyStatusRow.CreateAll(FakeRead.Of(groups), new HashSet<string>());

        Assert.Equal(
            [
                new BaseKeyStatusRow($"도구 › {Auto[0]}", $"1번째 {Auto[0]}-0", "F13", "준비됨"),
                new BaseKeyStatusRow($"도구 › {Auto[1]}", $"1번째 {Auto[1]}-0", "지정 필요", "첫 설정 도움에서 지정"),
                new BaseKeyStatusRow("도구 › 다른 그룹", "2번째 다른 그룹-1", "F14", "준비됨"),
            ],
            rows);
        Assert.Equal([(true, false, ""), (false, true, ""), (true, false, "")], rows.Select(row => (row.IsReady, row.NeedsKey, row.ProblemText)));
        Assert.Equal($"기준 서브툴: 1번째 {Auto[0]}-0", rows[0].BaseSubToolText);
    }

    [Fact]
    public void 쓸_수_없는_기준_키와_지정할_키가_없는_그룹은_이유를_보인다()
    {
        // F13을 두 그룹이 함께 써서 겹치고, 나머지 키는 메뉴가 모두 쓴다
        SubToolGroup[] groups = [Group(Auto[0], F13), Group("다른 그룹", F13), Group(Auto[1], 0)];
        var menuKeys = Enumerable.Range(14, 11).Concat(Enumerable.Range(9, 4)).Select(number => $"F{number}").ToHashSet();

        var rows = BaseKeyStatusRow.CreateAll(FakeRead.Of(groups), menuKeys);

        Assert.Equal(["기준 키 F13: 다른 서브툴과 겹침", "쓰이지 않는 기준 키(F13~F24, F9~F12)가 없음", "기준 키 F13: 다른 서브툴과 겹침"], rows.Select(row => row.State));
        Assert.All(rows, row => Assert.Equal(("", "", false, false, row.State), (row.BaseSubToolText, row.Key, row.IsReady, row.NeedsKey, row.ProblemText)));
    }

    [Fact]
    public void 메뉴_단축키를_읽지_못해도_있는_기준_키는_보이고_없는_그룹은_기준_키_없음이다()
    {
        SubToolGroup[] groups = [Group(Auto[0], F13), Group(Auto[1], 0)];

        var rows = BaseKeyStatusRow.CreateAll(FakeRead.Of(groups), menuKeys: null);

        Assert.Equal(["준비됨", "기준 키 없음"], rows.Select(row => row.State));
    }

    [Fact]
    public void 자동_등록_그룹이_쓰는_기존_단축키를_보이고_다른_그룹의_기존_단축키는_보이지_않는다()
    {
        SubToolGroup[] groups = [Group(Auto[0], 0, 1), Group("다른 그룹", 2)];

        var rows = BaseKeyStatusRow.CreateAll(FakeRead.Of(groups), new HashSet<string>());

        Assert.Equal([new BaseKeyStatusRow($"도구 › {Auto[0]}", $"2번째 {Auto[0]}-1", "A", "준비됨")], rows);
        // A를 바로 실행 키로 쓰면 새 키가 필요하다
        Assert.True(Assert.Single(BaseKeyStatusRow.CreateAll(FakeRead.Of(groups), new HashSet<string>(), new HashSet<int> { 'A' })).NeedsKey);
    }

    [Fact]
    public void 도구_정보가_없으면_줄이_없다() =>
        Assert.Empty(BaseKeyStatusRow.CreateAll(ToolReadResult.Empty, null));
}

using PaletteNudge.Relay;
using PaletteNudge.Tools;

namespace PaletteNudge.Tests.Tools;

public class KeySequenceBuilderTests
{
    private const int LetterA = 1;
    private const int Digit1 = 28;
    private const int F13 = 49;
    private const int F14 = 50;
    private const int F24 = 60;

    [Theory]
    [InlineData("G펜", "F13 .")]
    [InlineData("리얼 G 펜", "F13 . .")]
    [InlineData("둥근 펜", "F13 . . .")]
    [InlineData("스푼펜", "F13 , , ,")]
    [InlineData("캘리그라피", "F13 , ,")]
    [InlineData("거친 펜", "F13 ,")]
    [InlineData("DOT PEN", "F13")]
    public void 개발_PC의_펜_그룹에서_가까운_쪽으로_돌아_목표에_간다(string target, string expected)
    {
        // 목표 서브툴에 이미 단축키가 있어도 같은 방식으로 계산한다
        var pens = Group(
            ("G펜", LetterA), ("리얼 G 펜", 0), ("둥근 펜", 0), ("스푼펜", 0), ("캘리그라피", 0), ("거친 펜", 0), ("DOT PEN", F13));

        var result = Build(target, pens);

        Assert.Equal(expected, result.Keys?.KeysText);
        Assert.Equal(target, result.Keys?.Name);
        Assert.Equal(6, result.Base?.Index);
        Assert.Equal("", result.Problem);
    }

    [Theory]
    [InlineData(0, "F13")]
    [InlineData(1, "F13 .")]
    [InlineData(2, "F13 . .")] // 절반이면 앞뒤 거리가 같아 앞으로 간다
    [InlineData(3, "F13 ,")] // 순환 경계
    public void 서브툴이_짝수여도_가까운_쪽으로_간다(int target, string expected)
    {
        var group = Group(("0", F13), ("1", 0), ("2", 0), ("3", 0));

        Assert.Equal(expected, Build($"{target}", group).Keys?.KeysText);
    }

    [Fact]
    public void 서브툴이_하나뿐이면_기준_키만_보낸다()
    {
        Assert.Equal([(ushort)0x7C], Build("하나", Group(("하나", F13))).Keys?.VirtualKeys);
    }

    [Fact]
    public void 이동_키는_쉼표와_마침표의_가상_키_코드다()
    {
        var group = Group(("a", F24), ("b", 0), ("c", 0));

        Assert.Equal([(ushort)0x87, (ushort)0xBE], Build("b", group).Keys?.VirtualKeys);
        Assert.Equal([(ushort)0x87, (ushort)0xBC], Build("c", group).Keys?.VirtualKeys);
    }

    [Fact]
    public void 기준_키가_여러_개면_그룹에서_가장_앞의_것이_기준이다()
    {
        var result = Build("a", Group(("a", 0), ("b", F24), ("c", F13)));

        Assert.Equal((1, "F24"), (result.Base?.Index, result.Base?.Key.Name));
        Assert.Equal("F24 ,", result.Keys?.KeysText);
    }

    [Fact]
    public void 영문자나_숫자_단축키만_있으면_기준_키가_없다()
    {
        var result = Build("b", Group(("a", LetterA), ("b", Digit1)));

        Assert.Null(result.Keys);
        Assert.Equal("기준 키 없음", result.Problem);
    }

    [Fact]
    public void 기준_키가_다른_그룹의_서브툴과_겹치면_쓰지_않는다()
    {
        var result = Build("b", Group(("a", F13), ("b", 0)), Group(("c", F13)));

        Assert.Null(result.Keys);
        Assert.Contains("겹침", result.Problem);
    }

    [Fact]
    public void 기준_키가_숨긴_서브툴과_겹쳐도_쓰지_않는다()
    {
        var group = Group(("a", F13), ("b", 0));

        Assert.Contains("겹침", new KeySequenceBuilder(FakeRead.Of([group], F13), menuKeys: null).FindBase(group).Problem);
        Assert.NotNull(new KeySequenceBuilder(FakeRead.Of([group], F14), menuKeys: null).FindBase(group).Base);
    }

    [Fact]
    public void 기준_키가_메뉴_명령과_겹치면_쓰지_않는다()
    {
        var group = Group(("a", F13), ("b", 0));
        BaseResult FindBase(params string[] menuKeys) =>
            new KeySequenceBuilder(FakeRead.Of([group]), menuKeys.ToHashSet()).FindBase(group);

        Assert.Contains("메뉴 명령", FindBase("F13").Problem);
        Assert.NotNull(FindBase("F14", "1").Base);
    }

    [Fact]
    public void 목록에_없는_서브툴이면_이유를_돌려준다()
    {
        var result = Build("없음", Group(("a", F13)));

        Assert.Null(result.Keys);
        Assert.Equal("CSP에 없는 서브툴", result.Problem);
    }

    [Theory]
    [InlineData(F13, "F13", 0x7C)]
    [InlineData(F14, "F14", 0x7D)]
    [InlineData(F24, "F24", 0x87)]
    [InlineData(45, "F9", 0x78)]
    [InlineData(48, "F12", 0x7B)]
    public void 기준_키의_이름과_가상_키_코드를_안다(int value, string name, int virtualKey)
    {
        var key = KeyValueTable.FindBaseKey(value);

        Assert.Equal((name, (ushort)virtualKey, value), (key?.Name, key?.VirtualKey, key?.CspValue));
        Assert.Equal(name, new KeySequence("", [key!.VirtualKey]).KeysText);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(Digit1)]
    [InlineData(44)] // F8
    [InlineData(61)]
    public void 기준_키가_아닌_키는_찾지_않는다(int value)
    {
        Assert.Null(KeyValueTable.FindBaseKey(value));
    }

    [Theory]
    [InlineData(1, "A")]
    [InlineData(26, "Z")]
    [InlineData(27, "0(추정)")]
    [InlineData(Digit1, "1")]
    [InlineData(29, "2")]
    [InlineData(36, "9")]
    [InlineData(37, "F1")]
    [InlineData(48, "F12")]
    [InlineData(F13, "F13")]
    [InlineData(F24, "F24")]
    [InlineData(90, "/")]
    [InlineData(61, "알 수 없는 키(61)")]
    public void 키_값을_화면에_보일_이름으로_바꾼다(int value, string expected)
    {
        Assert.Equal(expected, KeyValueTable.NameOf(value));
    }

    [Fact]
    public void 목록에_기준_서브툴과_키_순서나_쓸_수_없는_이유를_보인다()
    {
        var items = ToolTreeItem.CreateAll(
            FakeRead.Of([Group(("a", 0), ("b", F13)), Group(("c", F14), ("d", 0)), Group(("e", 0))]),
            menuKeys: null);

        var groups = Assert.Single(items).Children;
        Assert.Equal(["기준 2번째 b, 키 F13", "기준 1번째 c, 키 F14", "기준 키 없음"], groups.Select(group => group.Detail));
        Assert.Equal(["F13 .", "F13"], groups[0].Children.Select(subTool => subTool.Detail));
        Assert.Equal(["F14", "F14 ."], groups[1].Children.Select(subTool => subTool.Detail));
        Assert.Equal(("기준 키 없음", null), (groups[2].Children[0].Detail, groups[2].Children[0].Keys));
        Assert.Equal("d, F14 .", groups[1].Children[1].FullText);
    }

    // 시험에서는 이름을 고유 ID로도 쓴다
    [Fact]
    public void F13에서_F24가_없는_그룹의_서브툴이면_남은_기준_키를_지정하는_계획을_준다()
    {
        SubToolGroup[] groups =
        [
            new("P", "펜", [new SubTool("a", "a", F13)]),
            new("Q", "연필", [new SubTool("b", "b", LetterA), new SubTool("c", "c", 0)]),
        ];
        var builder = new KeySequenceBuilder(FakeRead.Of(groups), new HashSet<string>());

        var planned = builder.PlanBaseFor("b");

        Assert.Equal(("도구", "Q", 1, "F14"), (planned?.ToolName, planned?.Group.Uuid, planned?.Base?.Index, planned?.Base?.Key.Name));
        Assert.Null(builder.PlanBaseFor("a"));
        Assert.Null(builder.PlanBaseFor("없음"));
    }

    [Fact]
    public void 겹쳐_쓸_수_없는_기준_키가_있는_그룹은_새로_지정하지_않는다()
    {
        SubToolGroup[] groups = [new("P", "펜", [new SubTool("a", "a", F13), new SubTool("b", "b", 0)])];

        Assert.Null(new KeySequenceBuilder(FakeRead.Of(groups), new HashSet<string> { "F13" }).PlanBaseFor("b"));
    }

    [Fact]
    public void 남은_기준_키를_정할_수_없으면_이유를_준다()
    {
        SubToolGroup[] groups = [new("P", "펜", [new SubTool("a", "a", 0)])];

        var planned = new KeySequenceBuilder(FakeRead.Of(groups), menuKeys: null).PlanBaseFor("a");

        Assert.Equal(("P", null), (planned?.Group.Uuid, planned?.Base));
        Assert.Contains("메뉴 단축키", planned?.Problem);
    }

    private static SubToolGroup Group(params (string Name, int Key)[] subTools) =>
        new("G", "그룹", subTools.Select(subTool => new SubTool(subTool.Name, subTool.Name, subTool.Key)).ToList());

    private static SequenceResult Build(string target, params SubToolGroup[] groups) =>
        new KeySequenceBuilder(FakeRead.Of(groups), menuKeys: null).Build(target);
}

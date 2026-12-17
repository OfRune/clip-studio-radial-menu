using PaletteNudge.Tools;

namespace PaletteNudge.Tests.Tools;

public class KeySequenceBuilderTests
{
    private const int LetterA = 1;
    private const int Key0 = 27;
    private const int Key1 = 28;
    private const int Key2 = 29;
    private const int Key9 = 36;

    [Theory]
    [InlineData("G펜", "1 .")]
    [InlineData("리얼 G 펜", "1 . .")]
    [InlineData("둥근 펜", "1 . . .")]
    [InlineData("스푼펜", "1 , , ,")]
    [InlineData("캘리그라피", "1 , ,")]
    [InlineData("거친 펜", "1 ,")]
    [InlineData("DOT PEN", "1")]
    public void 개발_PC의_펜_그룹에서_가까운_쪽으로_돌아_목표에_간다(string target, string expected)
    {
        // 목표 서브툴에 이미 단축키가 있어도 같은 방식으로 계산한다
        var pens = Group(
            ("G펜", LetterA), ("리얼 G 펜", 0), ("둥근 펜", 0), ("스푼펜", 0), ("캘리그라피", 0), ("거친 펜", 0), ("DOT PEN", Key1));

        var result = Build(target, pens);

        Assert.Equal(expected, result.Keys?.KeysText);
        Assert.Equal(target, result.Keys?.Name);
        Assert.Equal(6, result.Base?.Index);
        Assert.Equal("", result.Problem);
    }

    [Theory]
    [InlineData(0, "1")]
    [InlineData(1, "1 .")]
    [InlineData(2, "1 . .")] // 절반이면 앞뒤 거리가 같아 앞으로 간다
    [InlineData(3, "1 ,")] // 순환 경계
    public void 서브툴이_짝수여도_가까운_쪽으로_간다(int target, string expected)
    {
        var group = Group(("0", Key1), ("1", 0), ("2", 0), ("3", 0));

        Assert.Equal(expected, Build($"{target}", group).Keys?.KeysText);
    }

    [Fact]
    public void 서브툴이_하나뿐이면_기준_키만_보낸다()
    {
        Assert.Equal([(ushort)0x31], Build("하나", Group(("하나", Key1))).Keys?.VirtualKeys);
    }

    [Fact]
    public void 이동_키는_쉼표와_마침표의_가상_키_코드다()
    {
        var group = Group(("a", Key9), ("b", 0), ("c", 0));

        Assert.Equal([(ushort)0x39, (ushort)0xBE], Build("b", group).Keys?.VirtualKeys);
        Assert.Equal([(ushort)0x39, (ushort)0xBC], Build("c", group).Keys?.VirtualKeys);
    }

    [Fact]
    public void 숫자가_여러_개면_그룹에서_가장_앞의_것이_기준이다()
    {
        var result = Build("a", Group(("a", 0), ("b", Key9), ("c", Key1)));

        Assert.Equal((1, 9), (result.Base?.Index, result.Base?.Key.Digit));
        Assert.Equal("9 ,", result.Keys?.KeysText);
    }

    [Fact]
    public void 영문자_단축키만_있으면_기준_키가_없다()
    {
        var result = Build("b", Group(("a", LetterA), ("b", 0)));

        Assert.Null(result.Keys);
        Assert.Equal("기준 키 없음", result.Problem);
    }

    [Fact]
    public void 기준_키가_다른_그룹의_서브툴과_겹치면_쓰지_않는다()
    {
        var result = Build("b", Group(("a", Key1), ("b", 0)), Group(("c", Key1)));

        Assert.Null(result.Keys);
        Assert.Contains("겹침", result.Problem);
    }

    [Fact]
    public void 기준_키가_숨긴_서브툴과_겹쳐도_쓰지_않는다()
    {
        var group = Group(("a", Key1), ("b", 0));

        Assert.Contains("겹침", new KeySequenceBuilder(FakeRead.Of([group], Key1), menuKeys: null).FindBase(group).Problem);
        Assert.NotNull(new KeySequenceBuilder(FakeRead.Of([group], Key2), menuKeys: null).FindBase(group).Base);
    }

    [Fact]
    public void 기준_키가_메뉴_명령과_겹치면_쓰지_않는다()
    {
        var group = Group(("a", Key1), ("b", 0));
        BaseResult FindBase(params string[] menuKeys) =>
            new KeySequenceBuilder(FakeRead.Of([group]), menuKeys.ToHashSet()).FindBase(group);

        Assert.Contains("메뉴 명령", FindBase("1").Problem);
        Assert.NotNull(FindBase("2", "F1").Base);
    }

    [Fact]
    public void 목록에_없는_서브툴이면_이유를_돌려준다()
    {
        var result = Build("없음", Group(("a", Key1)));

        Assert.Null(result.Keys);
        Assert.Equal("CSP에 없는 서브툴", result.Problem);
    }

    [Theory]
    [InlineData(Key0, 0, false)]
    [InlineData(Key1, 1, true)]
    [InlineData(Key2, 2, false)]
    [InlineData(35, 8, false)]
    [InlineData(Key9, 9, true)]
    public void 숫자_키의_값과_확인_여부를_안다(int value, int digit, bool isConfirmed)
    {
        Assert.Equal(new DigitKey(digit, value, isConfirmed), KeyValueTable.FindDigit(value));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(26)] // Z
    [InlineData(37)] // F1
    public void 숫자가_아닌_키는_찾지_않는다(int value)
    {
        Assert.Null(KeyValueTable.FindDigit(value));
    }

    [Theory]
    [InlineData(1, "A")]
    [InlineData(26, "Z")]
    [InlineData(Key1, "1")]
    [InlineData(Key2, "2(추정)")]
    [InlineData(37, "F1(추정)")]
    [InlineData(49, "F13")]
    [InlineData(60, "F24(추정)")]
    [InlineData(90, "/")]
    [InlineData(61, "알 수 없는 키(61)")]
    public void 키_값을_화면에_보일_이름으로_바꾼다(int value, string expected)
    {
        Assert.Equal(expected, KeyValueTable.NameOf(value));
    }

    [Fact]
    public void 목록에_기준_서브툴과_키_순서를_보이고_추정_값이면_표시한다()
    {
        var items = ToolTreeItem.CreateAll(
            FakeRead.Of([Group(("a", 0), ("b", Key1)), Group(("c", Key2), ("d", 0)), Group(("e", 0))]),
            menuKeys: null);

        var groups = Assert.Single(items).Children;
        Assert.Equal(["기준 2번째 b, 키 1", "기준 1번째 c, 키 2(추정)", "기준 키 없음"], groups.Select(group => group.Detail));
        Assert.Equal(["1 .", "1"], groups[0].Children.Select(subTool => subTool.Detail));
        Assert.Equal(["2 (추정)", "2 . (추정)"], groups[1].Children.Select(subTool => subTool.Detail));
        Assert.Equal(("기준 키 없음", null), (groups[2].Children[0].Detail, groups[2].Children[0].Keys));
        Assert.Equal("d, 2 . (추정)", groups[1].Children[1].FullText);
    }

    // 시험에서는 이름을 고유 ID로도 쓴다
    private static SubToolGroup Group(params (string Name, int Key)[] subTools) =>
        new("G", "그룹", subTools.Select(subTool => new SubTool(subTool.Name, subTool.Name, subTool.Key)).ToList());

    private static SequenceResult Build(string target, params SubToolGroup[] groups) =>
        new KeySequenceBuilder(FakeRead.Of(groups), menuKeys: null).Build(target);
}

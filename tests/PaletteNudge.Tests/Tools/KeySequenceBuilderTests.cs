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

    [Theory]
    [InlineData("[", 0, "]", 0, "b", "F13 ]")]
    [InlineData("[", 0, "]", 0, "d", "F13 [")]
    [InlineData("F5", 0, "F6", 0, "c", "F13 F6 F6")]
    [InlineData("NULL", 0, ".", 0, "d", "F13 . . .")] // 이전 키가 없으면 앞으로만 돈다
    [InlineData(",", 0, "NULL", 0, "b", "F13 , , ,")] // 다음 키가 없으면 뒤로만 돈다
    [InlineData(",", 4, ".", 4, "c", "F13 Ctrl+. Ctrl+.")]
    public void CSP에서_바꾼_이전과_다음_보조_도구_단축키로_옮긴다(
        string previous, int previousModifier, string next, int nextModifier, string target, string expected)
    {
        var group = Group(("a", F13), ("b", 0), ("c", 0), ("d", 0));

        var keys = Build(group, StepKeys((previous, previousModifier), (next, nextModifier)), target).Keys!;

        Assert.Equal(expected, keys.KeysText);
        Assert.Equal(expected.Split(' ').Length, keys.VirtualKeys.Count);
    }

    [Fact]
    public void 옮길_키에_수정키가_있으면_그_단계에서만_수정키를_누른다()
    {
        var keys = Build(Group(("a", F13), ("b", 0), ("c", 0)), StepKeys((",", 0), (".", 6)), "b").Keys!;

        Assert.Equal([(ushort)0x7C, KeySequence.Period], keys.VirtualKeys);
        Assert.Equal([[], [KeySequence.Ctrl, KeySequence.Shift]], keys.Steps.Select(step => step.Modifiers));
        Assert.Equal(("subTool", "b"), (keys.LinkType, keys.TargetUuid));
    }

    [Fact]
    public void 옮길_키가_모두_없으면_기준_서브툴만_고를_수_있고_나머지는_이유를_알린다()
    {
        var group = Group(("a", F13), ("b", 0));
        var none = StepKeys(("NULL", 0), ("NULL", 0));

        Assert.Equal("F13", Build(group, none, "a").Keys?.KeysText);
        var result = Build(group, none, "b");
        Assert.Null(result.Keys);
        Assert.Contains("다음 보조 도구", result.Problem);
    }

    [Fact]
    public void 앱이_받는_키로는_옮기지_않는다()
    {
        const int F5 = 0x74;
        const int F6 = 0x75;
        var read = FakeRead.Of([Group(("a", F13), ("b", 0), ("c", 0), ("d", 0))]);
        var builder = new KeySequenceBuilder(read, menuKeys: null, new HashSet<int> { F6 }, StepKeys(("F5", 0), ("F6", 0)));

        Assert.Equal("F13 F5 F5 F5", builder.Build("b").Keys?.KeysText);
        Assert.Contains("바로 실행 키와 같습니다", builder.WithAppKeys(new HashSet<int> { F5, F6 }).Build("b").Problem);
        // 수정키가 붙은 키는 앱이 받지 않는다
        var combined = new KeySequenceBuilder(read, menuKeys: null, new HashSet<int> { F6 }, StepKeys(("NULL", 0), ("F6", 4)));
        Assert.Equal("F13 Ctrl+F6", combined.Build("b").Keys?.KeysText);
    }

    [Fact]
    public void 단축키를_읽지_못하면_기본_단축키를_쓰고_수정키가_없는_단축키를_먼저_쓴다()
    {
        Assert.Equal(SubToolStepKeys.Default, SubToolStepKeys.From(null, NoCharacter));
        Assert.Equal(SubToolStepKeys.Default, SubToolStepKeys.From(DefaultMenuShortcuts.All, NoCharacter));

        var keys = SubToolStepKeys.From(
            [new("subtoolnextsubtool", "F5", 4), new("subtoolnextsubtool", "모르는 키", 0), new("subtoolnextsubtool", "F6", 0)], NoCharacter);
        Assert.Equal((null, "F6"), (keys.Previous, keys.Next?.Text));
    }

    [Fact]
    public void 기준_키가_여러_개면_그룹에서_가장_앞의_것이_기준이다()
    {
        var result = Build("a", Group(("a", 0), ("b", F24), ("c", F13)));

        Assert.Equal((1, "F24"), (result.Base?.Index, result.Base?.Key.Name));
        Assert.Equal("F24 ,", result.Keys?.KeysText);
    }

    [Theory]
    [InlineData(LetterA, "A")]
    [InlineData(Digit1, "1")]
    [InlineData(41, "F5")]
    [InlineData(90, "/")]
    public void 이미_있는_단축키도_기준_키로_쓴다(int key, string name)
    {
        var group = Group(("a", 0), ("b", key), ("c", 0));

        Assert.Equal($"{name} ,", Build("a", group).Keys?.KeysText);
        Assert.Equal(name, Build("b", group).Keys?.KeysText);
        Assert.Null(new KeySequenceBuilder(FakeRead.Of([group]), new HashSet<string>()).PlanBaseFor("a"));
    }

    [Fact]
    public void 앱이_지정하는_기준_키가_있으면_더_앞에_있는_기존_단축키보다_먼저_쓴다()
    {
        Assert.Equal((2, "F13"), BaseOf(Group(("a", LetterA), ("b", Digit1), ("c", F13))));
        Assert.Equal((0, "A"), BaseOf(Group(("a", LetterA), ("b", Digit1), ("c", 0))));
    }

    [Theory]
    [InlineData(LetterA, "기준 키 A: 다른 서브툴과 겹침")] // 도구 단축키도 같은 A다
    [InlineData(2, "기준 키 B: 메뉴 명령이나 자동 동작과 겹침")]
    [InlineData(Digit1, "기준 키 1: 앱의 바로 실행 키나 세트 키와 같음")]
    [InlineData(27, "기준 키 0(추정): 앱이 보낼 수 없는 키")]
    public void 쓸_수_없는_기존_단축키는_이유를_알리고_다음_것을_쓴다(int key, string problem)
    {
        KeySequenceBuilder Builder(SubToolGroup group) => new(
            new ToolReadResult(
                [new Tool("T", "도구", [group], LetterA)], HasBrokenLinks: false, [LetterA, .. group.SubTools.Select(subTool => subTool.ShortcutKey).Where(value => value != 0)]),
            new HashSet<string> { "B" },
            new HashSet<int> { '1' });

        var alone = Group(("a", key), ("b", 0));
        Assert.Equal((null, problem), (Builder(alone).FindBase(alone).Base, Builder(alone).FindBase(alone).Problem));
        Assert.Equal((1, "F13"), (Builder(alone).PlanBaseFor("a")?.Base?.Index, Builder(alone).PlanBaseFor("a")?.Base?.Key.Name));
        var withNext = Group(("a", key), ("b", 3));
        Assert.Equal("C", Builder(withNext).FindBase(withNext).Base?.Key.Name);
    }

    [Fact]
    public void 도구나_그룹의_단축키는_기준_키로_쓰지_않는다()
    {
        var group = new SubToolGroup("G", "그룹", [new SubTool("a", "a", 0)], Digit1);
        var read = new ToolReadResult([new Tool("T", "도구", [group], LetterA)], HasBrokenLinks: false, [LetterA, Digit1]);

        Assert.Equal("기준 키 없음", new KeySequenceBuilder(read, new HashSet<string>()).FindBase(group).Problem);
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
        var builder = new KeySequenceBuilder(FakeRead.Of(groups), new HashSet<string> { "A" });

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

    private static (int, string) BaseOf(SubToolGroup group) =>
        new KeySequenceBuilder(FakeRead.Of([group]), new HashSet<string>()).FindBase(group).Base is { } found ? (found.Index, found.Key.Name) : default;

    private static char? NoCharacter(int virtualKey) => null;

    private static SubToolStepKeys StepKeys((string Name, int Modifier) previous, (string Name, int Modifier) next) => SubToolStepKeys.From(
        [
            .. new[] { new MenuShortcut("subtoolprevioussubtool", previous.Name, previous.Modifier), new MenuShortcut("subtoolnextsubtool", next.Name, next.Modifier) }
                .Where(shortcut => shortcut.KeyName != "NULL"),
        ],
        key => key switch { 0xDB => '[', 0xDD => ']', _ => null });

    private static SequenceResult Build(SubToolGroup group, SubToolStepKeys stepKeys, string target) =>
        new KeySequenceBuilder(FakeRead.Of([group]), menuKeys: null, stepKeys: stepKeys).Build(target);

    private static SequenceResult Build(string target, params SubToolGroup[] groups) =>
        new KeySequenceBuilder(FakeRead.Of(groups), menuKeys: null).Build(target);
}

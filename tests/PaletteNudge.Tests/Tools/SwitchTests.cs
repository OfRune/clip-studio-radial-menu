using PaletteNudge.Relay;
using PaletteNudge.Tools;

namespace PaletteNudge.Tests.Tools;

/// <summary>도구·그룹으로 바꾸기 연결(FR-052).</summary>
public class SwitchTests
{
    private const int LetterK = 11;
    private const int LetterX = 24;
    private const int F13 = 49;
    private const int Slash = 90;

    private static readonly SwitchTarget LayerMove = new(SwitchKind.Tool, "T");
    private static readonly SwitchTarget PenGroup = new(SwitchKind.Group, "P");

    [Fact]
    public void CSP_전체에서_하나만_쓰는_도구_키와_그룹_키는_그_키_하나를_보낸다()
    {
        // 그룹 P는 기준 키 F13도 있지만 그룹으로 바꾸기에는 그룹 키만 쓴다
        var builder = Builder(toolKey: LetterK, groupKey: LetterX, subToolKey: F13);

        var tool = builder.BuildSwitch(LayerMove)!;
        var group = builder.BuildSwitch(PenGroup)!;

        Assert.Equal(("레이어 이동", "", "K"), (tool.Name, tool.Problem, tool.Keys?.KeysText));
        Assert.Equal(("tool", "T"), (tool.Keys!.LinkType, tool.Keys.TargetUuid));
        Assert.Equal(("펜", "", (ushort)'X', "group", "P"), (group.Name, group.Problem, group.Keys!.VirtualKeys.Single(), group.Keys.LinkType, group.Keys.TargetUuid));
        Assert.Empty(group.Keys.Modifiers);
    }

    [Theory]
    [InlineData(27, 0, 0, "단축키 0(추정): 앱이 보낼 수 없는 키")]
    [InlineData(0, 0, 0, "단축키 없음")]
    public void 보낼_수_없거나_없는_키는_보내지_않고_이유를_준다(int toolKey, int groupKey, int subToolKey, string problem)
    {
        var result = Builder(toolKey, groupKey, subToolKey).BuildSwitch(LayerMove)!;

        Assert.Equal((problem, null, toolKey != 0), (result.Problem, result.Keys, result.HasKey));
    }

    [Theory]
    [InlineData(LetterK, LetterK, 0, "펜")] // 도구와 그룹이 같은 키
    [InlineData(LetterK, 0, LetterK, "G펜")] // 서브툴과 같은 키
    public void 다른_도구_그룹_서브툴과_같은_키도_보내고_번갈아_선택된다고_알린다(int toolKey, int groupKey, int subToolKey, string other)
    {
        var result = Builder(toolKey, groupKey, subToolKey).BuildSwitch(LayerMove)!;

        Assert.Equal(("", "K", true), (result.Problem, result.Keys?.KeysText, result.Keys?.Shared));
        Assert.Equal($"키 K를 함께 쓰는 항목: {other}. 누를 때마다 번갈아 선택됩니다", result.SharedNotice);
    }

    [Fact]
    public void 겹치지_않는_키는_겹침_안내가_없고_로그에_겹치지_않음으로_남긴다()
    {
        var result = Builder(LetterK, LetterX, F13).BuildSwitch(LayerMove)!;

        Assert.Equal(("", false), (result.SharedNotice, result.Keys?.Shared));
    }

    [Fact]
    public void 숨긴_서브툴까지_같은_키를_쓰는_항목의_이름을_모두_알리고_메뉴가_쓰는_키는_보내지_않는다()
    {
        // 그라데이션과 채우기처럼 두 도구가 G를 함께 쓰면 누를 때마다 번갈아 선택된다
        var read = FakeRead.Of([]) with
        {
            Tools = [new Tool("A", "그라데이션", [], 7), new Tool("B", "채우기", [], 7), new Tool("C", "돋보기", [], Slash)],
            UsedKeys = [7, 7, 7, Slash],
            KeyUsers = [new KeyUser("A", "그라데이션", 7), new KeyUser("B", "채우기", 7), new KeyUser("H", "숨긴 붓", 7), new KeyUser("C", "돋보기", Slash)],
        };

        var builder = new KeySequenceBuilder(read, new HashSet<string> { "/" });

        var shared = builder.BuildSwitch(new SwitchTarget(SwitchKind.Tool, "A"))!;
        Assert.Equal(("G", "키 G를 함께 쓰는 항목: 채우기, 숨긴 붓. 누를 때마다 번갈아 선택됩니다"), (shared.Keys?.KeysText, shared.SharedNotice));
        Assert.Equal("단축키 /: 메뉴 명령이나 자동 동작과 겹침", builder.BuildSwitch(new SwitchTarget(SwitchKind.Tool, "C"))!.Problem);
        Assert.Equal("/", new KeySequenceBuilder(read, null).BuildSwitch(new SwitchTarget(SwitchKind.Tool, "C"))!.Keys!.KeysText);
    }

    [Fact]
    public void 없는_도구나_종류가_다른_고유_ID는_찾지_않는다()
    {
        var builder = Builder(LetterK, LetterX, 0);

        Assert.Null(builder.BuildSwitch(new SwitchTarget(SwitchKind.Tool, "없음")));
        Assert.Null(builder.BuildSwitch(new SwitchTarget(SwitchKind.Group, "T")));
        Assert.Null(builder.BuildSwitch(new SwitchTarget(SwitchKind.Tool, "P")));
    }

    [Fact]
    public void 도구_목록의_도구와_그룹_줄에_키를_보이고_바꾸기_대상을_단다()
    {
        var builder = Builder(LetterK, LetterX, F13);
        var items = ToolTreeItem.CreateAll(Read(LetterK, LetterX, F13), menuKeys: null);

        var tool = Assert.Single(items);
        var group = Assert.Single(tool.Children);
        Assert.Equal(("도구 키 K", LayerMove, "K"), (tool.Detail, tool.Switch, tool.Keys?.KeysText));
        Assert.Equal(("기준 1번째 G펜, 키 F13 · 그룹 키 X", PenGroup), (group.Detail, group.Switch));
        Assert.Null(group.Children[0].Switch);
        Assert.NotNull(builder.BuildSwitch(PenGroup));
    }

    [Fact]
    public void 키가_없는_도구와_그룹은_이름_옆에_아무것도_더하지_않는다()
    {
        var tool = Assert.Single(ToolTreeItem.CreateAll(Read(0, 0, 0), menuKeys: null));

        Assert.Equal(("", "기준 키 없음"), (tool.Detail, tool.Children[0].Detail));
        Assert.Null(tool.Keys);
    }

    [Fact]
    public void 도구_목록에서_겹치는_키는_키와_함께_번갈아_선택된다고_보인다()
    {
        var tool = Assert.Single(ToolTreeItem.CreateAll(Read(LetterK, LetterK, 0), menuKeys: null));

        Assert.Equal("도구 키 K · 키 K를 함께 쓰는 항목: 펜. 누를 때마다 번갈아 선택됩니다", tool.Detail);
        Assert.Equal("기준 키 없음 · 그룹 키 K · 키 K를 함께 쓰는 항목: 레이어 이동. 누를 때마다 번갈아 선택됩니다", tool.Children[0].Detail);
    }

    [Theory]
    [InlineData(1, 'A')]
    [InlineData(26, 'Z')]
    [InlineData(28, '1')]
    [InlineData(36, '9')]
    [InlineData(37, 0x70)]
    [InlineData(60, 0x87)]
    [InlineData(Slash, 0xBF)]
    public void 확인한_키_번호는_가상_키로_바꾼다(int cspValue, int virtualKey)
    {
        Assert.Equal((ushort)virtualKey, KeyValueTable.VirtualKeyOf(cspValue));
        Assert.Equal(KeyValueTable.NameOf(cspValue), new KeySequence("", [(ushort)virtualKey]).KeysText);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(27)]
    [InlineData(61)]
    public void 추정이거나_모르는_키_번호는_바꾸지_않는다(int cspValue) => Assert.Null(KeyValueTable.VirtualKeyOf(cspValue));

    private static ToolReadResult Read(int toolKey, int groupKey, int subToolKey) => new(
        [new Tool("T", "레이어 이동", [new SubToolGroup("P", "펜", [new SubTool("G", "G펜", subToolKey)], groupKey)], toolKey)],
        HasBrokenLinks: false,
        [.. new[] { toolKey, groupKey, subToolKey }.Where(key => key != 0)])
    {
        KeyUsers = [.. new[] { new KeyUser("T", "레이어 이동", toolKey), new KeyUser("P", "펜", groupKey), new KeyUser("G", "G펜", subToolKey) }.Where(user => user.Key != 0)],
    };

    private static KeySequenceBuilder Builder(int toolKey, int groupKey, int subToolKey) =>
        new(Read(toolKey, groupKey, subToolKey), new HashSet<string>());
}

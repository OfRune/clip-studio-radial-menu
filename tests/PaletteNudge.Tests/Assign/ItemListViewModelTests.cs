namespace PaletteNudge.Tests.Assign;

/// <summary>슬롯 할당 화면의 항목 목록(ui-ux FR-042).</summary>
public sealed class ItemListViewModelTests : IDisposable
{
    private static readonly string[] FeatureNames = ["매크로", "저장 두 번", "단축키 기능", "저장", "열기"];

    private readonly AssignFixture _screen = new();

    public void Dispose() => _screen.Dispose();

    [Fact]
    public void 도구를_읽기_전에는_기능만_보이고_읽으면_도구_그룹_서브툴_뒤에_기능이_이어진다()
    {
        Assert.Equal(FeatureNames, Names());

        _screen.ReadTools();

        Assert.Equal([.. new[] { "펜", "펜", "G펜", "둥근 펜", "마커", "사인펜" }, .. FeatureNames], Names());
        Assert.Equal([0, 1, 2, 2, 1, 2, 0, 1, 0, 1, 1], _screen.Items.Rows.Select(row => row.Level));
        Assert.Equal(_screen.Items.Rows.Count, _screen.Items.Rows.Select(row => row.Key).Distinct().Count());
        // 도구와 그룹은 단축키가 없고, 사인펜은 연결하면 기준 키를 지정할 수 있다
        Assert.Equal([false, false, true, true, false, true, true, true, true, true, false], _screen.Items.Rows.Select(row => row.CanLink));
    }

    [Fact]
    public void 검색_칸_하나로_도구와_그룹과_서브툴과_기능을_함께_찾는다()
    {
        _screen.ReadTools();

        _screen.Items.SearchText = "사인";
        Assert.Equal(["펜", "마커", "사인펜"], Names());
        _screen.Items.SearchText = "마커";
        Assert.Equal(["펜", "마커"], Names());
        _screen.Items.SearchText = "기록한다";
        Assert.Equal(["단축키 기능", "저장"], Names());
        _screen.Items.SearchText = "없는 이름";
        Assert.Equal((0, "찾는 항목이 없습니다"), (_screen.Items.Rows.Count, _screen.Items.NoMatchText));
        _screen.Items.SearchText = "";

        Assert.Equal((11, ""), (_screen.Items.Rows.Count, _screen.Items.NoMatchText));
    }

    [Fact]
    public void 보이는_내용이_같으면_목록을_바꾸지_않고_바로_실행_키가_바뀌면_연결할_수_있는지_다시_본다()
    {
        _screen.ReadTools();
        var rows = _screen.Items.Rows;

        _screen.ReadTools();
        _screen.Slots.Link(_screen.Slots.Slots[0], _screen.Row("G펜").Tool!);
        Assert.Same(rows, _screen.Items.Rows);

        _screen.Slots.UseTools(null);
        Assert.NotSame(rows, _screen.Items.Rows);
        Assert.False(_screen.Row("사인펜").CanLink);
    }

    [Fact]
    public void 앱을_켠_뒤에_가져온_서브툴을_맨_위에_묶어_보이고_연결하거나_다시_읽어도_원래_그룹과_함께_남는다()
    {
        _screen.ReadTools();
        Assert.DoesNotContain("새로 추가됨", Names());

        _screen.Import(20, "새 붓");
        Assert.Equal(["새로 추가됨", "새 붓", "펜"], Names().Take(3));
        Assert.Equal(2, Names().Count(name => name == "새 붓"));
        Assert.Equal(_screen.Items.Rows.Count, _screen.Items.Rows.Select(row => row.Key).Distinct().Count());

        _screen.Assign.Assign(_screen.Items.Rows[0]);
        Assert.Null(_screen.Slots.Slots[0].Link);
        _screen.Assign.Assign(_screen.Items.Rows[1]);
        Assert.Equal("새 붓", _screen.Slots.Slots[0].ListName);
        _screen.Import(21, "새 연필");
        Assert.Equal(["새로 추가됨", "새 연필"], Names().Take(2));

        _screen.Items.SearchText = "G펜";
        Assert.DoesNotContain("새로 추가됨", Names());
        _screen.Items.SearchText = "연필";
        Assert.Equal(["새로 추가됨", "새 연필", "펜", "마커", "새 연필"], Names());
    }

    private string[] Names() => [.. _screen.Items.Rows.Select(row => row.Name)];
}

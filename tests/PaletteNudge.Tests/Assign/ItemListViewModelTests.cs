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
    public void 보이는_내용이_같으면_목록을_바꾸지_않고_슬롯_키가_바뀌면_연결할_수_있는지_다시_본다()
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

    private string[] Names() => [.. _screen.Items.Rows.Select(row => row.Name)];
}

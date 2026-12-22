using PaletteNudge.Features;
using PaletteNudge.Tools;

namespace PaletteNudge.Tests.Features;

/// <summary>기능 고르기 목록(shortcut-mapping FR-003, D13).</summary>
public class FeatureListViewModelTests
{
    private static readonly FeatureDb Db = FeatureDb.FromText(
        "id,kind,stage,name,description,command,defaultKeys,steps,first\n"
        + "F1,shortcut,파일,저장,작업을 저장한다.,filesave,Ctrl+S,,\n"
        + "F2,shortcut,보기,보기 왼쪽으로 회전,,viewrotateleft,-,,1\n"
        + "F3,shortcut,선택,모두 선택,,selectall,Ctrl+A,,\n"
        + "F4,shortcut,편집,복사,,copy,Ctrl+C,,\n"
        + "M1,macro,편집,모두 선택 후 복사,,,,F3;F4,\n");

    [Fact]
    public void 먼저_볼_기능_매크로_단축키_기능_순서로_묶고_묶음_안에서는_고를_수_있는_것을_먼저_보인다()
    {
        var list = new FeatureListViewModel(Db, new FeatureKeys([new MenuShortcut("copy", "C", 4), new MenuShortcut("selectall", "A", 4)], _ => null));

        Assert.Equal(["F2", "M1", "F3", "F4", "F1"], list.Rows.Select(row => row.Item.Id));
        Assert.Equal(["먼저 볼 기능", "매크로", "단축키 기능", "단축키 기능", "단축키 기능"], list.Rows.Select(row => row.Group));
        Assert.Equal("매크로 · 편집 · Ctrl+A → Ctrl+C", list.Rows[1].Detail);
        Assert.Equal((false, "단축키 기능 · 파일 · 단축키 없음"), (list.Rows[4].CanPick, list.Rows[4].Detail));
        Assert.Equal("", list.NoticeText);
    }

    [Fact]
    public void 이름_설명_작업_단계로_찾는다()
    {
        var list = new FeatureListViewModel(Db, new FeatureKeys([], _ => null));
        var changed = 0;
        list.PropertyChanged += (_, _) => changed++;

        list.SearchText = "저장한다";
        Assert.Equal(["F1"], list.Rows.Select(row => row.Item.Id));
        list.SearchText = "편집";
        Assert.Equal(["M1", "F4"], list.Rows.Select(row => row.Item.Id));
        list.SearchText = "";

        Assert.Equal(5, list.Rows.Count);
        Assert.Equal(3, changed);
    }

    [Fact]
    public void 단축키_파일을_읽지_못하면_기본_단축키로_보이고_알리며_다시_읽으면_바꾼다()
    {
        var list = new FeatureListViewModel(Db, new FeatureKeys(null, _ => null));
        Assert.Equal("단축키 기능 · 파일 · Ctrl+S", list.Rows.Single(row => row.Item.Id == "F1").Detail);
        Assert.StartsWith("CSP의 단축키 파일을 읽지 못해", list.NoticeText, StringComparison.Ordinal);

        list.UseKeys(new FeatureKeys([new MenuShortcut("filesave", "F7", 0)], _ => null));

        Assert.Equal("단축키 기능 · 파일 · F7", list.Rows.Single(row => row.Item.Id == "F1").Detail);
        Assert.Equal("", list.NoticeText);
    }

    [Fact]
    public void 내장_목록의_먼저_볼_기능은_D13의_단축키_기능_18개와_매크로_2개다()
    {
        var first = FeatureDb.BuiltIn.Items.Where(item => item.IsFirst).ToList();

        Assert.Equal(18, first.Count(item => item.Kind == FeatureKind.Shortcut));
        Assert.Equal(["F0535", "F0537"], first.Where(item => item.Kind == FeatureKind.Macro).Select(item => item.Id));
        Assert.Contains(first, item => item.Command == "viewrotateleft");
    }
}

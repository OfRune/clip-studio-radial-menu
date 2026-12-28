using PaletteNudge.Slots;
using PaletteNudge.Tools;

namespace PaletteNudge.Tests.Assign;

/// <summary>끌어 놓기, 맞바꾸기, 그룹째 넣기, 되돌리기(ui-ux FR-042).</summary>
public sealed class SlotDragUndoTests : IDisposable
{
    private const string Empty = "비어 있음";

    private readonly AssignFixture _screen = new();

    public SlotDragUndoTests() => _screen.ReadTools();

    public void Dispose() => _screen.Dispose();

    [Fact]
    public void 항목을_칸에_놓으면_그_칸에_연결하고_놓은_칸을_고르며_안_되는_항목은_이유만_보인다()
    {
        _screen.Assign.Drop(_screen.Row("G펜"), Slot(5));
        Assert.Equal(("G펜", 5, "슬롯 5에 연결했습니다: G펜"), (Slot(5).ListName, _screen.Assign.SelectedSlot.Number, _screen.Assign.MessageText));

        _screen.Assign.Drop(_screen.Row("열기"), Slot(2));
        Assert.Equal((Empty, 5), (Slot(2).ListName, _screen.Assign.SelectedSlot.Number));
        Assert.Contains("단축키 없음", _screen.Assign.ProblemText);
    }

    [Fact]
    public void 칸끼리_놓으면_표시_이름과_함께_맞바꾸고_한_번에_되돌린다()
    {
        _screen.Assign.Drop(_screen.Row("G펜"), Slot(1));
        _screen.Assign.Drop(_screen.Row("저장"), Slot(3));
        Slot(1).Label = "선 따기";
        var saved = 0;
        _screen.Presets.Changed += (_, _) => saved++;

        _screen.Assign.Drop(Slot(1), Slot(3));

        Assert.Equal(["저장", Empty, "선 따기"], _screen.Names.Take(3));
        Assert.Equal((3, 1), (_screen.Assign.SelectedSlot.Number, saved));
        Assert.Equal("선 따기", _screen.Presets.Saved[0].Slots[2].Link?.Label);
        _screen.Presets.Undo();
        Assert.Equal(["선 따기", Empty, "저장"], _screen.Names.Take(3));

        // 빈 칸에 놓으면 옮긴다
        _screen.Assign.Drop(Slot(1), Slot(2));
        Assert.Equal([Empty, "선 따기", "저장"], _screen.Names.Take(3));
    }

    [Fact]
    public void 같은_칸이나_빈_칸끼리_놓으면_되돌릴_것을_만들지_않는다()
    {
        _screen.Assign.Drop(Slot(1), Slot(1));
        _screen.Assign.Drop(Slot(1), Slot(2));

        Assert.False(_screen.Presets.CanUndo);
        Assert.Equal("", _screen.Assign.MessageText);
    }

    [Fact]
    public void 바로_실행_키의_줄을_고르면_그_줄에_연결하고_그대로_있으며_그룹째_넣기와_되돌리기에_들어가지_않는다()
    {
        _screen.Assign.CircleSlot = Slot(3);
        _screen.Assign.IsDirect = true;
        _screen.Assign.DirectKey = _screen.Slots.DirectKeys[1];
        Assert.Equal(("바로 실행 키 2", false), (_screen.Assign.SelectedSlot.Title, _screen.Assign.IsCircle));

        _screen.Assign.Assign(_screen.Row("G펜"));
        Assert.Equal(("G펜", "바로 실행 키 2에 연결했습니다: G펜"), (_screen.Slots.DirectKeys[1].ListName, _screen.Assign.MessageText));
        Assert.Same(_screen.Slots.DirectKeys[1], _screen.Assign.SelectedSlot);
        Assert.All(_screen.Names, name => Assert.Equal(Empty, name));
        Assert.False(_screen.Presets.CanUndo);

        // 원으로 돌아가면 고르던 칸이 남아 있다
        _screen.Assign.IsDirect = false;
        Assert.Same(Slot(3), _screen.Assign.SelectedSlot);
    }

    [Fact]
    public void 바로_실행_키에는_서브툴과_도구와_그룹과_기능과_매크로를_모두_연결하고_저장한다()
    {
        string[] names = ["G펜", "저장", "저장 두 번"];
        foreach (var (name, index) in names.Select((name, index) => (name, index)))
        {
            _screen.Assign.Drop(_screen.Row(name), Direct(index));
        }

        _screen.Slots.UseTools(new(ToolReadResult.Empty with
        {
            Tools = [new Tool("T", "레이어 이동", [new SubToolGroup("P", "펜", [new SubTool("G", "G펜", 0)], 50)], 51)],
            UsedKeys = [50, 51],
            KeyUsers = [new KeyUser("T", "레이어 이동", 51), new KeyUser("P", "펜", 50)],
        }, new HashSet<string>()));
        Assert.Equal("", _screen.Slots.Link(Direct(3), Switch(SwitchKind.Tool, "T")));
        Assert.Equal("", _screen.Slots.Link(Direct(4), Switch(SwitchKind.Group, "P")));
        foreach (var index in Enumerable.Range(0, 5))
        {
            Direct(index).Key.StartCapture();
            Direct(index).Key.Press(0x70 + index, hasModifier: false);
        }

        Assert.Equal(["subtool", "feature", "feature", "tool", "group"], _screen.Slots.DirectKeysToSettings().Select(row => row.Link?.Type));

        DirectKeyRow Direct(int index) => _screen.Slots.DirectKeys[index];
        static ToolTreeItem Switch(SwitchKind kind, string uuid) => new(uuid, "", [], null, null) { Switch = new SwitchTarget(kind, uuid) };
    }

    [Fact]
    public void 그룹째_넣으면_빈_칸에_순서대로_들어가고_한_번에_되돌린다()
    {
        _screen.Assign.Drop(_screen.Row("저장"), Slot(2));

        _screen.Assign.Fill(Group("펜"));

        Assert.Equal(["G펜", "저장", "둥근 펜", Empty], _screen.Names.Take(4));
        Assert.Equal(("빈 칸에 2개를 넣었습니다", 2), (_screen.Assign.MessageText, _screen.Assign.SelectedSlot.Number));
        _screen.Presets.Undo();
        Assert.Equal([Empty, "저장", Empty], _screen.Names.Take(3));
        Assert.Equal("", _screen.Assign.MessageText);
    }

    [Fact]
    public void 빈_칸이_모자라면_들어간_만큼만_넣고_개수를_알린다()
    {
        for (var number = 1; number <= 7; number++)
        {
            _screen.Assign.Drop(_screen.Row("저장"), Slot(number));
        }

        _screen.Assign.Fill(Group("펜"));
        Assert.Equal(("G펜", "빈 칸이 모자라 2개 중 1개를 넣었습니다"), (Slot(8).ListName, _screen.Assign.MessageText));
        _screen.Assign.Fill(Group("펜"));
        Assert.Equal("빈 칸이 모자라 2개 중 0개를 넣었습니다", _screen.Assign.MessageText);

        Assert.All(_screen.Names.Take(7), name => Assert.Equal("저장", name));
    }

    [Fact]
    public void 검색_중에_그룹째_넣어도_그룹의_서브툴을_모두_넣고_기준_키는_한_번만_묻는다()
    {
        var requested = 0;
        _screen.Slots.BaseKeyRequested += (_, _) => requested++;
        _screen.Items.SearchText = "둥근";

        _screen.Assign.Fill(Group("펜"));
        Assert.Equal(["G펜", "둥근 펜"], _screen.Names.Take(2));
        Assert.Equal(0, requested);

        _screen.Items.SearchText = "마커";
        _screen.Assign.Fill(Group("마커"));
        _screen.Assign.Fill(Group("마커"));
        Assert.Equal(["사인펜", "사인펜"], _screen.Names.Skip(2).Take(2));
        Assert.Equal(1, requested);
    }

    [Fact]
    public void 되돌리기는_한_단계씩_앞으로_가고_저장되며_그_사이에_고친_다른_칸의_이름은_남는다()
    {
        Assert.False(_screen.Presets.CanUndo);
        _screen.Assign.Drop(_screen.Row("G펜"), Slot(1));
        _screen.Assign.Drop(_screen.Row("저장"), Slot(2));
        _screen.Slots.Unlink(Slot(2));
        Slot(1).Label = "내 이름";

        _screen.Presets.Undo();
        Assert.Equal(["내 이름", "저장"], _screen.Names.Take(2));
        Assert.Equal("저장", _screen.Presets.Saved[0].Slots[1].Link?.Label);
        _screen.Presets.Undo();
        Assert.Equal(["내 이름", Empty], _screen.Names.Take(2));
        _screen.Presets.Undo();

        Assert.All(_screen.Names, name => Assert.Equal(Empty, name));
        Assert.False(_screen.Presets.CanUndo);
        _screen.Presets.Undo();
    }

    [Fact]
    public void 되돌리기는_최근_20단계까지이고_세트를_바꾸면_비운다()
    {
        for (var count = 0; count < 22; count++)
        {
            _screen.Assign.Drop(_screen.Row(count % 2 == 0 ? "G펜" : "저장"), Slot(1));
        }

        var steps = 0;
        for (; _screen.Presets.CanUndo; steps++)
        {
            _screen.Presets.Undo();
        }

        Assert.Equal((20, "저장"), (steps, Slot(1).ListName));
        _screen.Assign.Drop(_screen.Row("G펜"), Slot(1));
        _screen.Presets.Add();
        Assert.False(_screen.Presets.CanUndo);
        _screen.Presets.Move(1);
        Assert.Equal((false, "G펜"), (_screen.Presets.CanUndo, Slot(1).ListName));
    }

    private SlotRow Slot(int number) => _screen.Slots.Slots[number - 1];

    private PaletteNudge.Assign.ItemRow Group(string name) => _screen.Items.Rows.First(row => row.IsGroup && row.Name == name);
}

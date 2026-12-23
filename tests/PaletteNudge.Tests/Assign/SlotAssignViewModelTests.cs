namespace PaletteNudge.Tests.Assign;

/// <summary>칸을 고르고 항목을 눌러 연결하기(ui-ux FR-042).</summary>
public sealed class SlotAssignViewModelTests : IDisposable
{
    private readonly AssignFixture _screen = new();

    public void Dispose() => _screen.Dispose();

    [Fact]
    public void 처음에는_1번_칸이고_항목을_누를_때마다_연결하고_다음_칸으로_가며_8번에서_멈춘다()
    {
        _screen.ReadTools();
        var assign = _screen.Assign;
        Assert.Equal(1, assign.SelectedSlot.Number);

        assign.Assign(_screen.Row("G펜"));
        Assert.Equal((2, "슬롯 1에 연결했습니다: G펜", ""), (assign.SelectedSlot.Number, assign.MessageText, assign.ProblemText));
        for (var count = 0; count < 7; count++)
        {
            assign.Assign(_screen.Row("저장"));
        }

        Assert.Equal(["G펜", .. Enumerable.Repeat("저장", 7)], _screen.Slots.Slots.Select(slot => slot.ListName));
        Assert.Equal(8, assign.SelectedSlot.Number);
        assign.Assign(_screen.Row("둥근 펜"));
        Assert.Equal((8, "둥근 펜"), (assign.SelectedSlot.Number, assign.SelectedSlot.ListName));
    }

    [Fact]
    public void 연결할_수_없는_항목은_이유를_보이고_칸을_그대로_두며_칸을_바꾸면_이유를_지운다()
    {
        _screen.ReadTools();
        var assign = _screen.Assign;
        assign.SelectedSlot = _screen.Slots.Slots[2];
        assign.Assign(_screen.Row("저장"));
        assign.SelectedSlot = _screen.Slots.Slots[2];

        assign.Assign(_screen.Row("열기"));

        Assert.Equal((3, "", "저장"), (assign.SelectedSlot.Number, assign.MessageText, assign.SelectedSlot.ListName));
        Assert.Equal("열기: 연결할 수 없습니다(단축키 기능 · 파일 · 단축키 없음)", assign.ProblemText);
        assign.SelectedSlot = _screen.Slots.Slots[0];
        Assert.Equal("", assign.ProblemText);
    }

    [Fact]
    public void 도구_정보를_읽지_못해도_기능은_연결한다()
    {
        _screen.Assign.Assign(_screen.Row("저장 두 번"));

        Assert.Equal("M1", _screen.Slots.Slots[0].Link?.FeatureId);
        Assert.NotEqual("", _screen.Slots.ToolsNoticeText);
    }

    [Fact]
    public void 기준_키가_없는_그룹의_서브툴은_연결하고_기준_키_지정을_한_번_요청한다()
    {
        _screen.ReadTools();
        var requested = 0;
        _screen.Slots.BaseKeyRequested += (_, _) => requested++;

        _screen.Assign.Assign(_screen.Row("사인펜"));
        _screen.Assign.Assign(_screen.Row("사인펜"));

        Assert.Equal(1, requested);
        Assert.Equal(["사인펜", "사인펜"], _screen.Slots.Slots.Take(2).Select(slot => slot.ListName));
    }

    [Fact]
    public void 기능_묶음_줄은_연결하지_않고_칸을_그대로_둔다()
    {
        _screen.Assign.Assign(_screen.Row("매크로"));

        Assert.Equal((1, null), (_screen.Assign.SelectedSlot.Number, _screen.Slots.Slots[0].Link));
    }
}

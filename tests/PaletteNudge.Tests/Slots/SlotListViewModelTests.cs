using System.Windows.Input;
using PaletteNudge.Settings;
using PaletteNudge.Slots;

namespace PaletteNudge.Tests.Slots;

public class SlotListViewModelTests
{
    private const int F5 = 0x74;
    private const int F6 = 0x75;
    private const int F10 = 0x79;

    [Fact]
    public void 누른_키를_지정하고_저장할_값으로_알린다()
    {
        var list = new SlotListViewModel([]);
        var changed = 0;
        list.Changed += (_, _) => changed++;
        var slot = list.Slots[1];
        Assert.Equal("없음", slot.KeyText);

        slot.StartCapture();
        Assert.Equal("키를 누르세요", slot.KeyText);
        slot.Press(F5, hasModifier: false);

        Assert.Equal(("F5", false, 1), (slot.KeyText, slot.IsCapturing, changed));
        Assert.Equal([1, 2, 3, 4, 5], list.ToSettings().Select(saved => saved.No));
        Assert.Equal(new SlotKeySettings { Vk = F5, Name = "F5" }, list.ToSettings()[1].Key);
        Assert.Equal([null, F5, null, null, null], new SlotListViewModel(list.ToSettings()).Slots.Select(row => row.VirtualKey));
    }

    [Fact]
    public void 쓸_수_없는_키면_이유를_보이고_다른_키를_계속_기다린다()
    {
        var slot = new SlotListViewModel([Saved(1, F5)]).Slots[0];
        slot.StartCapture();

        slot.Press(F10, hasModifier: false);
        Assert.Contains("F10", slot.ProblemText);
        slot.Press(F6, hasModifier: true);
        Assert.Contains("키 하나만", slot.ProblemText);
        Assert.Equal((true, F5), (slot.IsCapturing, slot.VirtualKey));

        slot.Press(F6, hasModifier: false);
        Assert.Equal((false, F6, ""), (slot.IsCapturing, slot.VirtualKey, slot.ProblemText));
    }

    [Fact]
    public void 다른_슬롯이_쓰는_키는_거부하고_어느_슬롯인지_알린다()
    {
        var list = new SlotListViewModel([Saved(3, F5)]);
        list.Slots[0].StartCapture();
        list.Slots[0].Press(F5, hasModifier: false);

        Assert.Contains("슬롯 3", list.Slots[0].ProblemText);
        Assert.Null(list.Slots[0].VirtualKey);
    }

    [Fact]
    public void 같은_키를_다시_누르거나_취소하면_바뀐_것으로_알리지_않는다()
    {
        var list = new SlotListViewModel([Saved(1, F5)]);
        var changed = 0;
        list.Changed += (_, _) => changed++;
        var slot = list.Slots[0];

        slot.StartCapture();
        slot.Press(F5, hasModifier: false);
        slot.StartCapture();
        slot.CancelCapture();
        slot.Press(F6, hasModifier: false);

        Assert.Equal((0, F5, "F5"), (changed, slot.VirtualKey, slot.KeyText));
    }

    [Fact]
    public void 입력_중에도_Tab은_받지_않고_칸을_옮기는_데_쓰게_둔다()
    {
        var slot = new SlotListViewModel([]).Slots[0];
        slot.StartCapture();

        Assert.False(slot.HandleKey(Key.Tab, hasModifier: false, isRepeat: false));
        Assert.False(slot.HandleKey(Key.Tab, hasModifier: true, isRepeat: false));
        Assert.Equal((true, ""), (slot.IsCapturing, slot.ProblemText));
    }

    [Fact]
    public void 입력_중에는_창이_쓰는_키도_받고_입력_중이_아니면_받지_않는다()
    {
        var slot = new SlotListViewModel([]).Slots[0];
        Assert.False(slot.HandleKey(Key.Enter, hasModifier: false, isRepeat: false));

        slot.StartCapture();
        Assert.True(slot.HandleKey(Key.Enter, hasModifier: false, isRepeat: true));
        Assert.Equal("", slot.ProblemText);
        Assert.True(slot.HandleKey(Key.F10, hasModifier: false, isRepeat: false));
        Assert.Contains("F10", slot.ProblemText);
        Assert.True(slot.HandleKey(Key.Escape, hasModifier: false, isRepeat: false));
        Assert.False(slot.IsCapturing);

        slot.StartCapture();
        Assert.True(slot.HandleKey(Key.F5, hasModifier: false, isRepeat: false));
        Assert.Equal(F5, slot.VirtualKey);
    }

    [Fact]
    public void 지우면_비운다()
    {
        var list = new SlotListViewModel([Saved(1, F5)]);
        var slot = list.Slots[0];
        Assert.True(slot.CanClear);

        slot.Clear();

        Assert.False(slot.CanClear);
        Assert.Null(list.ToSettings()[0].Key);
    }

    [Fact]
    public void 저장된_값에_쓸_수_없거나_겹치는_키가_있으면_그_슬롯만_비운다()
    {
        var list = new SlotListViewModel([null, Saved(1, F5), Saved(2, F5), Saved(3, F10), Saved(4, F6), Saved(9, 0x76)]);

        Assert.Equal([F5, null, null, F6, null], list.Slots.Select(slot => slot.VirtualKey));
    }

    private static SlotSettings Saved(int number, int key) => new() { No = number, Key = new SlotKeySettings { Vk = key } };
}

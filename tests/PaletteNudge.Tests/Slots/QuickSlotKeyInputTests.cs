using PaletteNudge.Logging;
using PaletteNudge.Settings;
using PaletteNudge.Slots;

namespace PaletteNudge.Tests.Slots;

/// <summary>퀵슬롯 키 지정(ui-ux FR-036).</summary>
public class QuickSlotKeyInputTests
{
    private const int F2 = 0x71;
    private const int F5 = 0x74;
    private const int F6 = 0x75;
    private const int F10 = 0x79;

    [Fact]
    public void 기본값은_없고_지정하거나_지우면_저장할_값으로_알린다()
    {
        var list = Create(null);
        var changed = 0;
        list.Changed += (_, _) => changed++;
        Assert.Equal(("없음", false), (list.QuickSlotKey.KeyText, list.QuickSlotKey.CanClear));
        Assert.Null(list.QuickSlotKeyToSettings());

        Press(list.QuickSlotKey, F6);
        Assert.Equal((1, new SlotKeySettings { Vk = F6, Name = "F6" }), (changed, list.QuickSlotKeyToSettings()));
        Assert.Equal("퀵슬롯 키, 지금 F6", list.QuickSlotKey.KeyInputName);

        list.QuickSlotKey.Clear();
        Assert.Equal(2, changed);
        Assert.Null(list.QuickSlotKeyToSettings());
    }

    [Fact]
    public void 슬롯_키와_같은_거부_키와_조합은_이유를_보이고_지정하지_않는다()
    {
        var input = Create(null).QuickSlotKey;
        input.StartCapture();

        input.Press(F10, hasModifier: false);
        Assert.Contains("F9~F12", input.ProblemText);
        input.Press(F6, hasModifier: true);
        Assert.Contains("키 하나만", input.ProblemText);

        Assert.Null(input.VirtualKey);
    }

    [Fact]
    public void 글자_키는_지정하고_입력할_수_없다고_안내한다()
    {
        var list = Create(null);
        list.UseShortcuts(new ShortcutConflictChecker(new Dictionary<int, string>(), new Dictionary<string, string>()));

        Press(list.QuickSlotKey, 'Q');

        Assert.Equal(('Q', false), ((char)list.QuickSlotKey.VirtualKey!, list.QuickSlotKey.HasProblem));
        Assert.Contains("글자나 숫자를 입력할 수 없습니다", list.QuickSlotKey.NoticeText);
    }

    [Fact]
    public void 슬롯_키와_퀵슬롯_키는_서로_같은_키를_거부한다()
    {
        var list = Create(null, Saved(3, F5));

        Press(list.QuickSlotKey, F5);
        Assert.Null(list.QuickSlotKey.VirtualKey);
        Assert.Equal("F5은(는) 슬롯 3에서 쓰고 있습니다", list.QuickSlotKey.ProblemText);

        Press(list.QuickSlotKey, F6);
        Press(list.Slots[0], F6);
        Assert.Null(list.Slots[0].VirtualKey);
        Assert.Equal("F6은(는) 퀵슬롯 키로 쓰고 있습니다", list.Slots[0].ProblemText);
    }

    [Fact]
    public void CSP_단축키와_겹치면_막지_않고_안내하고_겹치지_않으면_안내가_없다()
    {
        var list = Create(null);
        list.UseShortcuts(new ShortcutConflictChecker(new Dictionary<int, string>(), new Dictionary<string, string> { ["F2"] = "cut" }));

        Press(list.QuickSlotKey, F2);
        Assert.Equal((F2, false), (list.QuickSlotKey.VirtualKey, list.QuickSlotKey.HasProblem));
        Assert.StartsWith("CSP의 메뉴 명령 \"cut\"과(와) 겹칩니다", list.QuickSlotKey.NoticeText);

        Press(list.QuickSlotKey, F6);
        Assert.Equal("", list.QuickSlotKey.NoticeText);
    }

    [Theory]
    [InlineData(F6, F6)]
    [InlineData(F5, null)]
    [InlineData(F10, null)]
    public void 저장한_키를_되살리고_쓸_수_없거나_슬롯_키와_같으면_비운다(int saved, int? expected) =>
        Assert.Equal(expected, Create(new SlotKeySettings { Vk = saved }, Saved(1, F5)).QuickSlotKey.VirtualKey);

    [Fact]
    public void 퀵슬롯_키를_그대로_보내는_연결은_막고_키를_지우면_다시_쓸_수_있다()
    {
        var link = new SlotLinkSettings { Type = SlotLinkSettings.KeysType, Label = "F6", Keys = "F6" };
        var list = Create(new SlotKeySettings { Vk = F6 }, new SlotSettings { No = 1, Link = link });
        Assert.Null(list.Slots[0].Keys);
        Assert.Equal("퀵슬롯 키와 같아서 보낼 수 없습니다", list.Slots[0].LinkProblemText);

        list.QuickSlotKey.Clear();

        Assert.NotNull(list.Slots[0].Keys);
        Assert.Equal("", list.Slots[0].LinkProblemText);
    }

    private static void Press(KeyInput input, int key)
    {
        input.StartCapture();
        input.Press(key, hasModifier: false);
    }

    private static SlotSettings Saved(int number, int key) => new() { No = number, Key = new SlotKeySettings { Vk = key } };

    private static SlotListViewModel Create(SlotKeySettings? quickSlotKey, params SlotSettings[] saved) =>
        new(saved, NullLog.Instance, quickSlotKey);
}

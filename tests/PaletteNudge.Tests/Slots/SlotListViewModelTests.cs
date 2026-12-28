using System.IO;
using System.Windows.Input;
using PaletteNudge.Features;
using PaletteNudge.Logging;
using PaletteNudge.Relay;
using PaletteNudge.Settings;
using PaletteNudge.Slots;
using PaletteNudge.Tools;

namespace PaletteNudge.Tests.Slots;

public sealed class SlotListViewModelTests : IDisposable
{
    private const int F5 = 0x74;
    private const int F6 = 0x75;
    private const int F10 = 0x79;
    private const int LetterK = 11;
    private const int LetterX = 24;

    private readonly string _root = Directory.CreateTempSubdirectory("paletteNudge-test-").FullName;
    private readonly LogService _log;

    public SlotListViewModelTests() => _log = new LogService(_root);

    public void Dispose()
    {
        Assert.True(_log.Close(TimeSpan.FromSeconds(30)));
        Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public void 누른_키를_지정하고_저장할_값으로_알린다()
    {
        var list = Create();
        var changed = 0;
        list.Changed += (_, _) => changed++;
        var slot = list.Slots[1];
        Assert.Equal("없음", slot.KeyText);

        slot.StartCapture();
        Assert.Equal("키를 누르세요", slot.KeyText);
        slot.Press(F5, hasModifier: false);

        Assert.Equal(("F5", false, 1), (slot.KeyText, slot.IsCapturing, changed));
        Assert.Equal([1, 2, 3, 4, 5, 6, 7, 8], list.ToSettings().Select(saved => saved.No));
        Assert.Equal(new SlotKeySettings { Vk = F5, Name = "F5" }, list.ToSettings()[1].Key);
        Assert.Equal([null, F5, null, null, null, null, null, null], Create([.. list.ToSettings()]).Slots.Select(row => row.VirtualKey));
    }

    [Fact]
    public void 쓸_수_없는_키면_이유를_보이고_다른_키를_계속_기다린다()
    {
        var slot = Create(Saved(1, F5)).Slots[0];
        slot.StartCapture();

        slot.Press(F10, hasModifier: false);
        Assert.Contains("F9~F12", slot.ProblemText);
        slot.Press(F6, hasModifier: true);
        Assert.Contains("키 하나만", slot.ProblemText);
        Assert.Equal((true, F5), (slot.IsCapturing, slot.VirtualKey));

        slot.Press(F6, hasModifier: false);
        Assert.Equal((false, F6, ""), (slot.IsCapturing, slot.VirtualKey, slot.ProblemText));
    }

    [Fact]
    public void 다른_슬롯이_쓰는_키는_거부하고_어느_슬롯인지_알린다()
    {
        var list = Create(Saved(3, F5));
        list.Slots[0].StartCapture();
        list.Slots[0].Press(F5, hasModifier: false);

        Assert.Contains("슬롯 3", list.Slots[0].ProblemText);
        Assert.Null(list.Slots[0].VirtualKey);
    }

    [Fact]
    public void 같은_키를_다시_누르거나_취소하면_바뀐_것으로_알리지_않는다()
    {
        var list = Create(Saved(1, F5));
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
        var slot = Create().Slots[0];
        slot.StartCapture();

        Assert.False(slot.HandleKey(Key.Tab, hasModifier: false, isRepeat: false));
        Assert.False(slot.HandleKey(Key.Tab, hasModifier: true, isRepeat: false));
        Assert.Equal((true, ""), (slot.IsCapturing, slot.ProblemText));
    }

    [Fact]
    public void 입력_중에는_창이_쓰는_키도_받고_입력_중이_아니면_받지_않는다()
    {
        var slot = Create().Slots[0];
        Assert.False(slot.HandleKey(Key.Enter, hasModifier: false, isRepeat: false));

        slot.StartCapture();
        Assert.True(slot.HandleKey(Key.Enter, hasModifier: false, isRepeat: true));
        Assert.Equal("", slot.ProblemText);
        Assert.True(slot.HandleKey(Key.F10, hasModifier: false, isRepeat: false));
        Assert.Contains("F9~F12", slot.ProblemText);
        Assert.True(slot.HandleKey(Key.Escape, hasModifier: false, isRepeat: false));
        Assert.False(slot.IsCapturing);

        slot.StartCapture();
        Assert.True(slot.HandleKey(Key.F5, hasModifier: false, isRepeat: false));
        Assert.Equal(F5, slot.VirtualKey);
    }

    [Fact]
    public void 지우면_비운다()
    {
        var list = Create(Saved(1, F5));
        var slot = list.Slots[0];
        Assert.True(slot.CanClear);

        slot.Clear();

        Assert.False(slot.CanClear);
        Assert.Null(list.ToSettings()[0].Key);
    }

    [Fact]
    public void 저장된_값에_쓸_수_없거나_겹치는_키가_있으면_그_슬롯만_비운다()
    {
        var list = Create(null, Saved(1, F5), Saved(2, F5), Saved(3, F10), Saved(4, F6), Saved(9, 0x76));

        Assert.Equal([F5, null, null, F6, null, null, null, null], list.Slots.Select(slot => slot.VirtualKey));
    }

    [Fact]
    public void 고른_서브툴을_연결하면_키_순서를_쓰고_저장하고_로그에_남긴다()
    {
        var list = Create(Saved(1, F5));
        var changed = 0;
        list.Changed += (_, _) => changed++;
        list.UseTools(Tools(("G", "G펜", 49), ("R", "둥근 펜", 0)));
        var slot = list.Slots[0];
        Assert.Equal("비어 있음", slot.LinkText);

        Assert.True(list.CanLink(Item("R", "둥근 펜")));
        Assert.Equal("", list.Link(slot, Item("R", "둥근 펜")));
        Assert.Equal("", list.Link(slot, Item("R", "둥근 펜")));

        Assert.Equal([0x7C, KeySequence.Period], slot.Keys!.VirtualKeys);
        Assert.Equal("둥근 펜  (F13 .)", slot.LinkText);
        Assert.Equal((1, F5), (changed, slot.VirtualKey));
        var restored = Create([.. list.ToSettings()]);
        restored.UseTools(Tools(("G", "G펜", 49), ("R", "둥근 펜", 0)));
        Assert.Equal(slot.Keys.VirtualKeys, restored.Slots[0].Keys!.VirtualKeys);

        list.Unlink(slot);
        Assert.Equal((null, null, 2), (slot.Link, slot.Keys, changed));
        Assert.True(_log.Close(TimeSpan.FromSeconds(30)));
        var log = File.ReadAllText(Assert.Single(Directory.GetFiles(_root)));
        Assert.Contains("\"kind\":\"link\",\"data\":{\"slot\":1,\"before\":null,\"after\":\"둥근 펜\",\"type\":\"subTool\",\"uuid\":\"R\",\"shared\":null,\"by\":\"user\"}", log);
        Assert.Contains("\"before\":\"둥근 펜\",\"after\":null,\"type\":null,\"uuid\":null", log);
    }

    [Fact]
    public void 도구_정보를_읽기_전에는_키_순서가_없는_서브툴을_연결할_수_없다()
    {
        var list = Create();
        var pencil = new ToolTreeItem("연필", "기준 키 없음", [], SubToolUuid: "P");

        Assert.False(list.CanLink(pencil));
        Assert.Equal("연필: 연결할 수 없습니다(기준 키 없음)", list.Link(list.Slots[0], pencil));
        Assert.Null(list.Slots[0].Link);
    }

    [Fact]
    public void 기준_키가_없는_그룹의_서브툴은_연결하고_남은_기준_키_지정을_요청한다()
    {
        var list = Create();
        list.UseTools(Tools(new HashSet<string>(), ("G", "G펜", 0), ("R", "둥근 펜", 0)));
        var requested = new List<string>();
        list.BaseKeyRequested += (_, group) => requested.Add(group);

        var round = new ToolTreeItem("둥근 펜", "기준 키 없음", [], SubToolUuid: "R");
        Assert.Equal("", list.Link(list.Slots[0], round));
        // 같은 그룹을 이어서 연결할 때는 다시 묻지 않고, 같은 칸에 같은 서브툴을 다시 연결하면 묻는다
        list.Link(list.Slots[1], new ToolTreeItem("G펜", "기준 키 없음", [], SubToolUuid: "G"));
        Assert.Equal(["S"], requested);
        list.Link(list.Slots[0], round);

        Assert.Equal(["S", "S"], requested);
        Assert.Equal(("둥근 펜", null), (list.Slots[0].LinkText, list.Slots[0].Keys));
        Assert.Equal("기준 키가 아직 없습니다. 첫 설정 도움에서 이 그룹에 F13을(를) 지정하면 동작합니다", list.Slots[0].LinkProblemText);
    }

    [Fact]
    public void 남은_기준_키가_없으면_연결하되_요청하지_않고_슬롯_줄에_이유를_보인다()
    {
        var list = Create();
        var allKeys = Enumerable.Range(9, 16).Select(number => $"F{number}").ToHashSet();
        list.UseTools(Tools(allKeys, ("G", "G펜", 0)));
        var requested = 0;
        list.BaseKeyRequested += (_, _) => requested++;

        list.Link(list.Slots[0], new ToolTreeItem("G펜", "기준 키 없음", [], SubToolUuid: "G"));

        Assert.Equal(0, requested);
        Assert.Equal("G펜", list.Slots[0].LinkText);
        Assert.Equal("기준 키가 없고 지정할 수도 없습니다: 쓰이지 않는 기준 키(F13~F24, F9~F12)가 없음", list.Slots[0].LinkProblemText);
    }

    [Fact]
    public void 그룹의_기준_키가_겹쳐_쓸_수_없으면_새로_지정하지_않고_연결도_받지_않는다()
    {
        var list = Create();
        list.UseTools(Tools(new HashSet<string> { "F13" }, ("G", "G펜", 49), ("R", "둥근 펜", 0)));

        var problem = list.Link(list.Slots[0], new ToolTreeItem("둥근 펜", "기준 키 F13: 메뉴 명령이나 자동 동작과 겹침", [], SubToolUuid: "R"));

        Assert.Contains("겹침", problem);
        Assert.Null(list.Slots[0].Link);
    }

    [Fact]
    public void 도구나_그룹을_고르면_그_키_하나를_보내도록_연결하고_저장하고_로그에_남긴다()
    {
        var list = Create();
        var tools = SwitchTools(toolKey: LetterK, groupKey: LetterX);
        list.UseTools(tools);
        var slot = list.Slots[0];

        Assert.Equal("", list.Link(slot, new ToolTreeItem("레이어 이동", "도구 키 K", [], Switch: Tool)));
        Assert.Equal("", list.Link(list.Slots[1], new ToolTreeItem("펜", "", [], Switch: Group)));
        Assert.Equal(("레이어 이동 (도구)", "마지막에 쓴 서브툴이 선택됩니다"), (slot.ListName, slot.SwitchText));
        Assert.Equal(("펜 (그룹)", "그룹에서 마지막에 쓴 서브툴이 선택됩니다"), (list.Slots[1].ListName, list.Slots[1].SwitchText));

        Assert.Equal(("레이어 이동 (도구)  (K)", "레이어 이동", ""), (slot.LinkText, slot.Link!.Label, slot.LinkProblemText));
        Assert.Equal(("K", "tool", "T"), (slot.Keys!.KeysText, slot.Keys.LinkType, slot.Keys.TargetUuid));
        Assert.Equal("펜 (그룹)  (X)", list.Slots[1].LinkText);
        var saved = list.ToSettings();
        Assert.Equal(("tool", "T", "레이어 이동"), (saved[0].Link!.Type, saved[0].Link!.SubtoolUuid, saved[0].Link!.SubtoolName));
        Assert.Equal(("group", "P"), (saved[1].Link!.Type, saved[1].Link!.SubtoolUuid));
        var restored = Create([.. saved]);
        restored.UseTools(tools);
        Assert.Equal((Tool, Group), (restored.Slots[0].Link?.Switch, restored.Slots[1].Link?.Switch));
        Assert.Equal("K", restored.Slots[0].Keys?.KeysText);
        Assert.True(_log.Close(TimeSpan.FromSeconds(30)));
        var log = File.ReadAllText(Assert.Single(Directory.GetFiles(_root)));
        Assert.Contains("\"after\":\"레이어 이동\",\"type\":\"tool\",\"uuid\":\"T\"", log);
        Assert.Contains("\"after\":\"펜\",\"type\":\"group\",\"uuid\":\"P\",\"shared\":false", log);
    }

    [Fact]
    public void 다른_그룹과_같은_키도_연결하고_번갈아_선택된다고_안내하고_로그에_남긴다()
    {
        var list = Create();
        list.UseTools(SwitchTools(toolKey: LetterK, groupKey: LetterK));
        var slot = list.Slots[0];

        Assert.Equal("", list.Link(slot, new ToolTreeItem("펜", "", [], Switch: Group)));

        Assert.Equal(("K", true, ""), (slot.Keys?.KeysText, slot.Keys?.Shared, slot.LinkProblemText));
        Assert.Equal("키 K를 함께 쓰는 항목: 레이어 이동. 누를 때마다 번갈아 선택됩니다", slot.LinkNoticeText);
        list.UseTools(SwitchTools(toolKey: LetterK, groupKey: LetterX));
        Assert.Equal(("X", ""), (slot.Keys?.KeysText, slot.LinkNoticeText));
        Assert.True(_log.Close(TimeSpan.FromSeconds(30)));
        Assert.Contains("\"type\":\"group\",\"uuid\":\"P\",\"shared\":true", File.ReadAllText(Assert.Single(Directory.GetFiles(_root))));
    }

    [Fact]
    public void 다시_읽은_도구_키가_메뉴와_겹치거나_도구가_없어지면_보내지_않고_이유를_보인다()
    {
        var list = Create();
        list.UseTools(SwitchTools(toolKey: LetterK, groupKey: LetterX));
        list.Link(list.Slots[0], new ToolTreeItem("레이어 이동", "", [], Switch: Tool));
        var slot = list.Slots[0];

        list.UseTools(SwitchTools(toolKey: LetterK, groupKey: LetterX, new HashSet<string> { "K" }));
        Assert.Equal((null, "키를 보낼 수 없습니다: 단축키 K: 메뉴 명령이나 자동 동작과 겹침"), (slot.Keys, slot.LinkProblemText));
        list.UseTools(new KeySequenceBuilder(ToolReadResult.Empty, null));
        Assert.Equal((null, "연결 대상을 찾을 수 없습니다. CSP에서 지운 도구나 그룹입니다. 오른쪽 목록에서 다시 연결하세요"), (slot.Keys, slot.LinkProblemText));
        Assert.Equal(Tool, slot.Link?.Switch);
    }

    [Fact]
    public void 키가_없는_도구는_연결하지_않고_이유를_알린다()
    {
        var list = Create();
        list.UseTools(SwitchTools(toolKey: 0, groupKey: LetterX));

        var problem = list.Link(list.Slots[0], new ToolTreeItem("레이어 이동", "", [], Switch: Tool));

        Assert.Equal(("레이어 이동 (도구): 연결할 수 없습니다(단축키 없음)", null), (problem, list.Slots[0].Link));
    }

    [Fact]
    public void 도구_키가_슬롯_키와_같으면_되풀이되므로_보내지_않고_그_키를_슬롯_키로_받지_않는다()
    {
        var list = Create(Saved(2, 'K'));
        list.UseTools(SwitchTools(toolKey: LetterK, groupKey: LetterX));
        Assert.Equal("슬롯 2의 슬롯 키와 같아서 보낼 수 없습니다", list.Link(list.Slots[0], new ToolTreeItem("레이어 이동", "", [], Switch: Tool)));

        list.Link(list.Slots[0], new ToolTreeItem("펜", "", [], Switch: Group));
        list.Slots[2].StartCapture();
        list.Slots[2].Press('X', hasModifier: false);

        Assert.Null(list.Slots[2].VirtualKey);
        Assert.Contains("슬롯 1", list.Slots[2].ProblemText);
    }

    [Fact]
    public void 설정_파일의_F9에서_F12_슬롯_키는_기준_키라서_비운다()
    {
        var list = Create(Saved(1, 0x78), Saved(2, 0x7B), Saved(3, 0x77));

        Assert.Equal([null, null, 0x77, null, null, null, null, null], list.Slots.Select(slot => slot.VirtualKey));
    }

    [Fact]
    public void 이름이_바뀌면_연결을_유지하고_새_이름을_저장한다()
    {
        var list = Create(Linked(2, "G", "G펜"));
        var changed = 0;
        list.Changed += (_, _) => changed++;

        list.UseTools(Tools(("G", "G펜", 49)));
        Assert.Equal(0, changed);
        list.UseTools(Tools(("G", "새 펜", 49)));

        Assert.Equal((1, "새 펜"), (changed, list.ToSettings()[1].Link!.SubtoolName));
    }

    [Fact]
    public void 쓸_수_없는_연결은_지우지_않고_이유를_보이며_보내지_않는다()
    {
        var list = Create(Linked(1, "G", "G펜"));
        var slot = list.Slots[0];
        Assert.Contains("아직 읽지 못했습니다", slot.LinkProblemText);

        list.UseTools(Tools(("R", "둥근 펜", 49)));
        Assert.StartsWith("연결 대상을 찾을 수 없습니다", slot.LinkProblemText, StringComparison.Ordinal);

        list.UseTools(Tools(("G", "G펜", 0)));
        Assert.Equal("기준 키가 없고 지정할 수도 없습니다: CSP의 메뉴 단축키를 읽지 못해, 쓰이지 않는 기준 키를 고를 수 없습니다", slot.LinkProblemText);
        Assert.Equal((null, "G펜"), (slot.Keys, slot.LinkText));

        list.UseTools(Tools(("G", "G펜", 49)));
        Assert.Equal("", slot.LinkProblemText);
        Assert.NotNull(slot.Keys);
    }

    [Fact]
    public void 같은_서브툴을_두_슬롯에_연결할_수_있다()
    {
        var list = Create();
        list.UseTools(Tools(("G", "G펜", 49)));

        list.Link(list.Slots[0], Item("G", "G펜"));
        list.Link(list.Slots[1], Item("G", "G펜"));

        Assert.All(list.Slots.Take(2), slot => Assert.NotNull(slot.Keys));
    }

    [Fact]
    public void 표시_이름을_바꿔_저장하고_비우면_서브툴_이름으로_되돌린다()
    {
        var list = Create(Linked(1, "G", "G펜"));
        list.UseTools(Tools(("G", "G펜", 49)));
        var changed = 0;
        list.Changed += (_, _) => changed++;
        var slot = list.Slots[0];
        Assert.Equal("G펜", slot.Label);

        slot.Label = " 선 따기 ";
        slot.Label = "선 따기";
        Assert.Equal(("선 따기", 1), (slot.Label, changed));
        list.Link(slot, Item("G", "G펜"));
        list.UseTools(Tools(("G", "새 펜", 49)));
        Assert.Equal(("선 따기", "새 펜  (F13)"), (slot.Label, slot.LinkText));
        Assert.Equal("선 따기", Create([.. list.ToSettings()]).Slots[0].Label);

        slot.Label = " ";
        Assert.Equal("새 펜", slot.Label);
        list.UseTools(Tools(("G", "또 새 펜", 49)));
        Assert.Equal("또 새 펜", slot.Label);

        list.Slots[1].Label = "연결 없음";
        Assert.Equal("", list.Slots[1].Label);
    }

    [Fact]
    public void 표시_이름은_20자까지만_쓰고_설명은_저장된_값을_지킨다()
    {
        var saved = Linked(1, "G", "G펜") with
        {
            Link = new SlotLinkSettings { SubtoolUuid = "G", SubtoolName = "G펜", Label = new string('가', 25), Description = "선화용" },
        };

        var link = Create(saved).ToSettings()[0].Link!;

        Assert.Equal((new string('가', 20), "선화용"), (link.Label, link.Description));
        Assert.Equal(new string('a', 19), SlotLink.Create("G", new string('a', 19) + "🖌️").Label);
    }

    [Fact]
    public void CSP를_찾지_못하면_CSP_연결로_가라고_하고_도구_정보를_못_읽으면_다시_읽으라고_한다()
    {
        var list = Create();
        Assert.Equal(("CSP의 도구 정보를 읽지 못해 서브툴을 고를 수 없습니다. \"도구 정보 다시 읽기\"를 누르세요", ""), (list.ToolsNoticeText, list.CspNoticeText));

        list.UseCspMissing(true);
        Assert.StartsWith("CSP를 찾지 못했습니다. 슬롯 키는 지금 지정할 수 있습니다", list.CspNoticeText, StringComparison.Ordinal);
        Assert.Equal("", list.ToolsNoticeText);
        list.Slots[0].StartCapture();
        list.Slots[0].Press(F5, hasModifier: false);
        Assert.Equal(F5, list.Slots[0].VirtualKey);

        list.UseCspMissing(false);
        list.UseTools(Tools(("G", "G펜", 49)));
        Assert.Equal(("", ""), (list.ToolsNoticeText, list.CspNoticeText));
    }

    [Fact]
    public void 슬롯이_모두_비어_있으면_연결하라는_안내를_보인다()
    {
        const string Hint = "오른쪽 목록에서 항목을 눌러 연결하세요";
        var list = Create();
        list.UseTools(Tools(("G", "G펜", 49)));
        var notified = 0;
        list.PropertyChanged += (_, _) => notified++;
        Assert.Equal(Hint, list.EmptyHintText);

        list.Link(list.Slots[3], Item("G", "G펜"));
        Assert.Equal(("", 1), (list.EmptyHintText, notified));

        list.Unlink(list.Slots[3]);
        Assert.Equal((Hint, 2), (list.EmptyHintText, notified));
        Assert.Equal("", Create(Linked(2, "G", "G펜")).EmptyHintText);
    }

    [Fact]
    public void 칸_목록에는_표시_이름을_보이고_오류에만_표시를_붙인다()
    {
        var list = Create(Linked(1, "G", "G펜"), Saved(2, 0x71));
        list.UseTools(Tools(("G", "G펜", 49)));
        list.UseShortcuts(Checker());
        list.Slots[0].Label = "선 따기";

        Assert.Equal(["선 따기", "비어 있음"], list.Slots.Take(2).Select(slot => slot.ListName));
        Assert.NotEqual("", list.Slots[1].NoticeText);
        Assert.Equal(["", "", ""], list.Slots.Take(3).Select(slot => slot.MarkText));
        list.UseTools(new KeySequenceBuilder(ToolReadResult.Empty, null));
        Assert.Equal("!", list.Slots[0].MarkText);
        Assert.Contains("연결 대상을 찾을 수 없습니다", list.Slots[0].FullText);
    }

    [Fact]
    public void 기능을_연결하고_ID로_저장하며_도구_정보가_없어도_쓰고_로그에_남긴다()
    {
        var list = Create();
        var keys = Keys(new MenuShortcut("filesave", "S", 4));
        list.UseFeatures(FeatureTable, keys);

        Assert.Equal("", list.Link(list.Slots[0], Row(keys, "F1")));
        list.Slots[0].Label = "빨리 저장";

        var saved = list.ToSettings()[0].Link!;
        Assert.Equal(("feature", "F1", "", ""), (saved.Type, saved.FeatureId, saved.SubtoolUuid, saved.Keys));
        var restored = Create([.. list.ToSettings()]);
        restored.UseFeatures(FeatureTable, Keys(new MenuShortcut("filesave", "S", 4)));
        var slot = restored.Slots[0];
        Assert.Equal(("저장  (Ctrl+S)", "빨리 저장", "", ""), (slot.LinkText, slot.Label, slot.LinkProblemText, slot.LinkNoticeText));
        Assert.Equal("Ctrl+S", slot.Keys!.StepsText);
        Assert.True(_log.Close(TimeSpan.FromSeconds(30)));
        Assert.Contains("\"after\":\"저장\",\"type\":\"feature\",\"uuid\":\"F1\"", File.ReadAllText(Assert.Single(Directory.GetFiles(_root))));
    }

    [Fact]
    public void 여러_서브툴을_한_번에_넣을_때_안_되는_것이_있으면_하나도_넣지_않고_이유를_알린다()
    {
        var list = Create();
        list.UseTools(Tools(("G", "G펜", 49), ("R", "둥근 펜", 0)));

        var result = list.LinkAll([Item("G", "G펜"), new ToolTreeItem("연필", "기준 키 없음", [], SubToolUuid: "없는 ID"), Item("R", "둥근 펜")]);

        Assert.Equal((0, "연필: 연결할 수 없습니다(기준 키 없음)"), result);
        Assert.All(list.Slots, slot => Assert.Null(slot.Link));
        Assert.False(list.CanUndo);
        Assert.Equal((2, ""), list.LinkAll([Item("G", "G펜"), Item("R", "둥근 펜")]));
        Assert.Equal(["G펜", "둥근 펜"], list.Slots.Take(2).Select(slot => slot.ListName));
    }

    [Fact]
    public void 서브툴을_고를_때_보내는_키는_저장된_설정에_있어도_슬롯_키나_세트_키로_받지_않는다()
    {
        foreach (var baseKey in KeyValueTable.BaseKeys)
        {
            // 기준 서브툴에서 앞뒤로 가는 순서까지 모두 본다
            SubTool[] subTools = [new("A", "가", baseKey.CspValue), new("B", "나", 0), new("C", "다", 0)];
            var read = ToolReadResult.Empty with { Tools = [new Tool("T", "펜", [new SubToolGroup("S", "펜", subTools)])], UsedKeys = [baseKey.CspValue] };
            var tools = new KeySequenceBuilder(read, null);
            var items = ToolTreeItem.CreateAll(read, null)[0].Children[0].Children;
            Assert.All(items, item => Assert.NotNull(item.Keys));
            foreach (var sent in items.SelectMany(item => item.Keys!.VirtualKeys).Distinct())
            {
                var list = new SlotListViewModel([Saved(2, sent)], _log);
                var presets = new PaletteNudge.Presets.PresetListViewModel([new PresetSettings { Name = "A", Key = new SlotKeySettings { Vk = sent } }], "A", list, _ => true);
                list.UseTools(tools);

                Assert.Equal((null, null), (list.Slots[1].VirtualKey, presets.Presets[0].VirtualKey));
                Assert.All(items, item => Assert.Equal(("", ""), (list.Link(list.Slots[0], item), list.Slots[0].LinkProblemText)));
            }
        }
    }

    [Fact]
    public void 기존_단축키를_기준_키로_쓰다가_슬롯_키로_정하면_보내지_않고_이유를_보인다()
    {
        var list = Create(Linked(1, "R", "둥근 펜"));
        var requested = 0;
        list.BaseKeyRequested += (_, _) => requested++;
        list.UseTools(Tools(new HashSet<string>(), ("G", "G펜", 1), ("R", "둥근 펜", 0)));
        Assert.Equal(("A .", ""), (list.Slots[0].Keys?.KeysText, list.Slots[0].LinkProblemText));
        Assert.Equal("", list.Link(list.Slots[1], Item("G", "G펜")));
        Assert.Equal(0, requested);

        list.Slots[2].StartCapture();
        list.Slots[2].Press('A', hasModifier: false);
        Assert.Contains('A', list.AppKeys);
        Assert.Null(list.Slots[0].Keys);
        Assert.Contains("F13을(를) 지정하면", list.Slots[0].LinkProblemText);

        list.Slots[2].Clear();
        Assert.Equal(("A .", ""), (list.Slots[0].Keys?.KeysText, list.Slots[0].LinkProblemText));
    }

    [Fact]
    public void 단축키가_없는_기능은_고를_수_없고_이미_연결했으면_이유를_보이고_다시_읽으면_쓴다()
    {
        var list = Create(Feature(1, "F1"));
        var keys = Keys();
        list.UseFeatures(FeatureTable, keys);

        Assert.False(list.CanLink(Row(keys, "F1")));
        Assert.Equal("저장: 연결할 수 없습니다(단축키 기능 · 파일 · 단축키 없음)", list.Link(list.Slots[1], Row(keys, "F1")));
        Assert.Null(list.Slots[1].Link);
        Assert.Null(list.Slots[0].Keys);
        Assert.StartsWith("이 기능을 보낼 수 없습니다: 단축키 없음", list.Slots[0].LinkProblemText, StringComparison.Ordinal);

        keys = Keys(new MenuShortcut("filesave", "F7", 0));
        list.UseFeatures(FeatureTable, keys);
        Assert.Equal(("", "F7"), (list.Slots[0].LinkProblemText, list.Slots[0].Keys?.StepsText));
    }

    [Fact]
    public void 단축키_파일을_읽지_못하면_기본_단축키로_보내고_알리며_기능_목록에서_사라진_기능은_다시_연결하라고_한다()
    {
        var list = Create(Feature(1, "F1"), Feature(2, "F9"));

        list.UseFeatures(FeatureTable, new FeatureKeys(null, _ => null));

        Assert.Equal("Ctrl+S", list.Slots[0].Keys?.StepsText);
        Assert.StartsWith("CSP의 단축키 파일을 읽지 못해", list.Slots[0].LinkNoticeText, StringComparison.Ordinal);
        Assert.Null(list.Slots[1].Keys);
        Assert.Equal("연결한 기능을 기능 목록에서 찾을 수 없습니다. 오른쪽 목록에서 다시 연결하세요", list.Slots[1].LinkProblemText);
        Assert.Equal("F9", list.ToSettings()[1].Link?.FeatureId);
    }

    [Fact]
    public void 저장한_키_조합_연결은_계속_보내고_기능으로_바꾸라고_알린다()
    {
        var list = Create(new SlotSettings { No = 1, Link = new SlotLinkSettings { Type = "keys", Label = "색조", Keys = "ctrl+f13" } });

        var slot = list.Slots[0];
        Assert.Equal(("키 Ctrl+F13", "색조", ""), (slot.LinkText, slot.Label, slot.LinkProblemText));
        Assert.Equal([KeySequence.Ctrl], slot.Keys!.Modifiers);
        Assert.Equal("키 조합 연결은 새로 만들 수 없습니다. 오른쪽 목록의 기능으로 바꾸세요", slot.LinkNoticeText);
        Assert.Equal(("keys", "Ctrl+F13"), (list.ToSettings()[0].Link!.Type, list.ToSettings()[0].Link!.Keys));
    }

    [Fact]
    public void 슬롯_키를_조합키_없이_보내는_기능은_연결할_수_없고_연결한_기능의_키는_슬롯_키로_쓸_수_없다()
    {
        var list = Create(Saved(2, F5));
        var keys = Keys(new MenuShortcut("filesave", "F5", 0), new MenuShortcut("selectall", "F6", 0), new MenuShortcut("copy", "F5", 4));
        list.UseFeatures(FeatureTable, keys);

        Assert.Equal("슬롯 2의 슬롯 키와 같아서 보낼 수 없습니다", list.Link(list.Slots[0], Row(keys, "F1")));
        // 매크로는 단계 하나라도 슬롯 키를 조합키 없이 보내면 막는다. 조합키가 붙은 Ctrl+F5는 슬롯 키로 받지 않는다
        Assert.Equal("", list.Link(list.Slots[0], Row(keys, "M1")));
        list.Slots[2].StartCapture();
        list.Slots[2].Press(F6, hasModifier: false);

        Assert.Contains("슬롯 1에 연결한 키", list.Slots[2].ProblemText);
        Assert.Null(list.Slots[2].VirtualKey);
    }

    [Fact]
    public void 설정_파일에서_슬롯_키와_겹친_키_조합은_보내지_않고_슬롯_키를_지우면_다시_쓴다()
    {
        var keys = new SlotSettings { No = 1, Link = new SlotLinkSettings { Type = "keys", Keys = "F5" } };
        var broken = new SlotSettings { No = 3, Link = new SlotLinkSettings { Type = "keys", Keys = "Ctrl+" } };
        var list = Create(keys, Saved(2, F5), broken);
        Assert.Null(list.Slots[0].Keys);
        Assert.Contains("슬롯 2", list.Slots[0].LinkProblemText);
        Assert.Null(list.Slots[2].Link);

        list.Slots[1].Clear();

        Assert.NotNull(list.Slots[0].Keys);
    }

    [Fact]
    public void CSP_단축키와_겹치는_키도_지정하고_쓸_수_없게_되는_단축키를_알린다()
    {
        var list = Create();
        list.UseShortcuts(Checker());
        var slot = list.Slots[0];
        slot.StartCapture();

        slot.Press(0x71, hasModifier: false);

        Assert.Equal((0x71, false, ""), (slot.VirtualKey, slot.HasProblem, slot.ProblemText));
        Assert.Equal("CSP의 메뉴 명령 \"cut\"과(와) 겹칩니다. 앱이 켜져 있는 동안 CSP에서 이 단축키는 쓸 수 없습니다", slot.NoticeText);
    }

    [Fact]
    public void 지정한_뒤_CSP에서_쓰게_된_키는_지우지_않고_알리며_읽기_전에도_알린다()
    {
        var list = Create(Saved(1, 0x71), Saved(2, F5));
        Assert.Equal(ShortcutConflictChecker.NotReadNotice, list.Slots[1].NoticeText);

        list.UseShortcuts(Checker());

        Assert.Equal((0x71, ""), (list.Slots[0].VirtualKey, list.Slots[0].ProblemText));
        Assert.StartsWith("CSP의 메뉴 명령 \"cut\"과(와) 겹칩니다", list.Slots[0].NoticeText);
        Assert.Equal("", list.Slots[1].NoticeText);

        list.Slots[0].Clear();
        Assert.Equal(("", ""), (list.Slots[0].ProblemText, list.Slots[0].NoticeText));
    }

    [Fact]
    public void 첫_실행_기본_키는_슬롯_8개에_들어가고_F1부터_F4_줄에만_겹침을_알린다()
    {
        var list = Create([.. SlotKeyDefaults.Apply(new AppSettings()).Slots]);

        list.UseShortcuts(new ShortcutConflictChecker(
            new Dictionary<int, string>(),
            new Dictionary<string, string> { ["F1"] = "helponlinehowto", ["F2"] = "cut", ["F3"] = "copy", ["F4"] = "paste" }));

        Assert.Equal([0x70, 0x71, 0x72, 0x73, 0x74, 0x75, 0x76, 0x77], list.Slots.Select(slot => slot.VirtualKey));
        Assert.All(list.Slots, slot => Assert.False(slot.HasProblem));
        Assert.All(list.Slots.Take(4), slot => Assert.StartsWith("CSP의 메뉴 명령", slot.NoticeText));
        Assert.All(list.Slots.Skip(4), slot => Assert.Equal("", slot.NoticeText));
    }

    [Fact]
    public void 여덟째_슬롯도_다른_슬롯의_키는_거부한다()
    {
        var list = Create(Saved(1, 0x70));
        var last = list.Slots[7];
        last.StartCapture();

        last.Press(0x70, hasModifier: false);

        Assert.Equal((8, null), (last.Number, last.VirtualKey));
        Assert.Contains("슬롯 1", last.ProblemText);
    }

    private static readonly FeatureDb FeatureTable = FeatureDb.FromText(
        "id,kind,stage,name,description,command,defaultKeys,steps\n"
        + "F1,shortcut,파일,저장,,filesave,Ctrl+S,\n"
        + "F2,shortcut,선택,모두 선택,,selectall,,\n"
        + "F3,shortcut,편집,복사,,copy,,\n"
        + "M1,macro,편집,모두 선택 후 복사,,,,F2;F3\n");

    private static FeatureKeys Keys(params MenuShortcut[] shortcuts) => new(shortcuts, _ => null);

    private static FeatureRow Row(FeatureKeys keys, string id) =>
        new FeatureListViewModel(FeatureTable, keys).Rows.Single(row => row.Item.Id == id);

    private static SlotSettings Feature(int number, string id) =>
        new() { No = number, Link = new SlotLinkSettings { Type = "feature", FeatureId = id, Label = "저장", SubtoolName = "저장" } };

    private static ShortcutConflictChecker Checker() =>
        new(new Dictionary<int, string> { [16] = "펜" }, new Dictionary<string, string> { ["F2"] = "cut" });

    private SlotListViewModel Create(params SlotSettings?[] saved) => new(saved, _log);

    private static ToolTreeItem Item(string uuid, string name) => new(name, "", [], new KeySequence(name, [0x7C]), uuid);

    private static KeySequenceBuilder Tools(params (string Uuid, string Name, int Key)[] subTools) => Tools(null, subTools);

    /// <param name="menuKeys">메뉴가 쓰는 키. 읽지 못했으면 null.</param>
    private static KeySequenceBuilder Tools(IReadOnlySet<string>? menuKeys, params (string Uuid, string Name, int Key)[] subTools) => new(
        ToolReadResult.Empty with
        {
            Tools = [new Tool("T", "펜", [new SubToolGroup("S", "펜", [.. subTools.Select(item => new SubTool(item.Uuid, item.Name, item.Key))])])],
            UsedKeys = [.. subTools.Select(item => item.Key).Where(key => key != 0)],
        },
        menuKeys);

    private static readonly SwitchTarget Tool = new(SwitchKind.Tool, "T");
    private static readonly SwitchTarget Group = new(SwitchKind.Group, "P");

    /// <summary>도구 "레이어 이동"(T) 안에 그룹 "펜"(P)과 서브툴 G펜이 있다.</summary>
    /// <param name="menuKeys">메뉴가 쓰는 키. 없으면 메뉴가 아무 키도 쓰지 않는다.</param>
    private static KeySequenceBuilder SwitchTools(int toolKey, int groupKey, IReadOnlySet<string>? menuKeys = null) => new(
        ToolReadResult.Empty with
        {
            Tools = [new Tool("T", "레이어 이동", [new SubToolGroup("P", "펜", [new SubTool("G", "G펜", 0)], groupKey)], toolKey)],
            UsedKeys = [.. new[] { toolKey, groupKey }.Where(key => key != 0)],
            KeyUsers = [.. new[] { new KeyUser("T", "레이어 이동", toolKey), new KeyUser("P", "펜", groupKey) }.Where(user => user.Key != 0)],
        },
        menuKeys ?? new HashSet<string>());

    private static SlotSettings Linked(int number, string uuid, string name) =>
        new() { No = number, Link = new SlotLinkSettings { SubtoolUuid = uuid, SubtoolName = name } };

    private static SlotSettings Saved(int number, int key) => new() { No = number, Key = new SlotKeySettings { Vk = key } };
}

using PaletteNudge.Logging;
using PaletteNudge.Presets;
using PaletteNudge.Settings;
using PaletteNudge.Slots;

namespace PaletteNudge.Tests.Presets;

/// <summary>세트마다 하나씩 있는 세트 키(ui-ux FR-036, preset FR-011, FR-013).</summary>
public class SetKeyTests
{
    private const int F2 = 0x71;
    private const int F5 = 0x74;
    private const int F6 = 0x75;
    private const int F10 = 0x79;

    [Fact]
    public void 처음에는_없고_지정하거나_지우면_그_세트에만_저장하고_한_번씩_알린다()
    {
        var (_, presets) = Create([Set("A"), Set("B")]);
        var changed = 0;
        presets.Changed += (_, _) => changed++;
        Assert.Equal(("없음", false), (presets.Presets[1].KeyText, presets.Presets[1].CanClear));

        Press(presets.Presets[1], F6);
        Assert.Equal((1, null, new SlotKeySettings { Vk = F6, Name = "F6" }), (changed, presets.Saved[0].Key, presets.Saved[1].Key));
        Assert.Equal("세트 \"B\"의 세트 키, 지금 F6", presets.Presets[1].KeyInputName);

        presets.Presets[1].Clear();
        Assert.Equal((2, null), (changed, presets.Saved[1].Key));
    }

    [Fact]
    public void 편집할_세트나_이름을_바꾸고_연결을_고쳐도_키는_그_세트에_남고_새_세트와_가져온_세트에는_없다()
    {
        var (slots, presets) = Create([Set("A", F5), Set("B", F6)]);

        presets.Apply("B");
        presets.NameText = "선화";
        presets.Rename();
        slots.Slots[0].Label = "";
        presets.Add();
        presets.Import([new PresetSettings { Name = "C" }]);

        Assert.Equal([F5, F6, null, null], presets.Saved.Select(preset => preset.Key?.Vk));
        Assert.Equal([F5, F6], slots.AppKeys.Order());
    }

    [Fact]
    public void 세트를_지우면_키도_풀려_다른_세트에_쓸_수_있다()
    {
        var (slots, presets) = Create([Set("A", F5), Set("B", F6)]);

        presets.Delete();
        Assert.Equal([F6], slots.AppKeys);
        Press(presets.Presets[0], F5);

        Assert.Equal(F5, Assert.Single(presets.Saved).Key?.Vk);
    }

    [Fact]
    public void 거부_키와_조합은_이유를_보이고_지정하지_않는다()
    {
        var row = Create([Set("A")]).Presets.Presets[0];
        row.StartCapture();

        row.Press(F10, hasModifier: false);
        Assert.Contains("F9~F12", row.ProblemText);
        row.Press(F6, hasModifier: true);
        Assert.Contains("키 하나만", row.ProblemText);

        Assert.Null(row.VirtualKey);
    }

    [Fact]
    public void 다른_세트_키나_바로_실행_키와_같은_키는_서로_거부하고_어디에서_쓰는지_알린다()
    {
        var (slots, presets) = Create([Set("A", F6), Set("B")], new SlotSettings { No = 3, Key = new SlotKeySettings { Vk = F5 } });

        Press(presets.Presets[1], F5);
        Assert.Equal((null, "F5은(는) 바로 실행 키 3에서 쓰고 있습니다"), (presets.Presets[1].VirtualKey, presets.Presets[1].ProblemText));
        presets.Presets[1].Press(F6, hasModifier: false);
        Assert.Equal((null, "F6은(는) 세트 \"A\"에서 쓰고 있습니다"), (presets.Presets[1].VirtualKey, presets.Presets[1].ProblemText));
        Press(slots.DirectKeys[0].Key, F6);
        Assert.Equal((null, "F6은(는) 세트 \"A\"에서 쓰고 있습니다"), (slots.DirectKeys[0].Key.VirtualKey, slots.DirectKeys[0].Key.ProblemText));
    }

    [Fact]
    public void 글자_키나_CSP_단축키와_겹치는_키는_막지_않고_안내한다()
    {
        var (slots, presets) = Create([Set("A")]);
        var row = presets.Presets[0];
        slots.UseShortcuts(new ShortcutConflictChecker(new Dictionary<int, string>(), new Dictionary<string, string> { ["F2"] = "cut" }));

        Press(row, 'Q');
        Assert.Equal(('Q', false), ((char)row.VirtualKey!, row.HasProblem));
        Assert.Contains("글자나 숫자를 입력할 수 없습니다", row.NoticeText);
        Press(row, F2);
        Assert.Equal((F2, false), (row.VirtualKey, row.HasProblem));
        Assert.StartsWith("CSP의 메뉴 명령 \"cut\"과(와) 겹칩니다", row.NoticeText);
        Press(row, F6);
        Assert.Equal("", row.NoticeText);
    }

    [Fact]
    public void 저장된_키가_쓸_수_없거나_바로_실행_키나_앞_세트와_같으면_그_세트만_비운다()
    {
        var (_, presets) = Create(
            [Set("A", F10), Set("B", F5), Set("C", F6), Set("D", F6), Set("E", F2)], new SlotSettings { No = 1, Key = new SlotKeySettings { Vk = F5 } });

        Assert.Equal([null, null, F6, null, F2], presets.Presets.Select(row => row.VirtualKey));
        Assert.Equal([null, null, F6, null, F2], presets.Saved.Select(preset => preset.Key?.Vk));
    }

    [Fact]
    public void 세트_키를_그대로_보내는_연결은_막고_세트_이름이_바뀌면_이유도_바뀌며_키를_지우면_다시_쓸_수_있다()
    {
        var (slots, presets) = Create([Set("A", F6, Keys("F6")), Set("B")], new SlotSettings { No = 1, Link = Keys("F6") });
        Assert.Equal((null, "세트 \"A\"의 세트 키와 같아서 보낼 수 없습니다"), (slots.Slots[0].Keys, slots.Slots[0].LinkProblemText));

        presets.NameText = "선화";
        presets.Rename();
        Assert.StartsWith("세트 \"선화\"의", slots.Slots[0].LinkProblemText);

        presets.Presets[0].Clear();
        Assert.Equal((true, ""), (slots.Slots[0].Keys is not null, slots.Slots[0].LinkProblemText));
    }

    [Fact]
    public void 편집하지_않는_세트의_칸도_읽고_맞바꾸며_편집하는_세트의_칸은_그대로다()
    {
        var (slots, presets) = Create([Set("A", F5, Keys("Ctrl+F13")), Set("B", F6, Keys("Ctrl+F14"), Keys("F5"))], new SlotSettings { No = 1, Link = Keys("Ctrl+F13") });
        var other = presets.Presets[1];
        var changed = 0;
        presets.Changed += (_, _) => changed++;

        var read = presets.SlotsOf(other);
        Assert.Equal([1, 2, 3, 4, 5, 6, 7, 8], read.Select(slot => slot.Number));
        Assert.Equal((true, "세트 \"A\"의 세트 키와 같아서 보낼 수 없습니다"), (read[0].Keys is not null, read[1].LinkProblemText));
        Assert.Same(slots.Slots, presets.SlotsOf(presets.Presets[0]));

        presets.Swap(other, 1, 3);

        Assert.Equal((null, "F5", "Ctrl+F14", 1), (presets.Saved[1].Slots[0].Link, presets.Saved[1].Slots[1].Link?.Keys, presets.Saved[1].Slots[2].Link?.Keys, changed));
        Assert.Equal((F6, "Ctrl+F13", false), (presets.Saved[1].Key?.Vk, slots.Slots[0].Label, presets.CanUndo));
        presets.Apply("B");
        Assert.Equal("Ctrl+F14", slots.Slots[2].Label);
    }

    [Fact]
    public void 지운_세트의_칸은_비어_있고_맞바꿔도_아무것도_바뀌지_않는다()
    {
        var (_, presets) = Create([Set("A", F5, Keys("Ctrl+F13")), Set("B")], new SlotSettings { No = 1, Link = Keys("Ctrl+F13") });
        var deleted = presets.Presets[0];
        presets.Delete();
        var changed = 0;
        presets.Changed += (_, _) => changed++;

        presets.Swap(deleted, 1, 2);

        Assert.Equal(0, changed);
        Assert.All(presets.SlotsOf(deleted), slot => Assert.Null(slot.Link));
    }

    private static void Press(KeyInput input, int key)
    {
        input.StartCapture();
        input.Press(key, hasModifier: false);
    }

    private static SlotLinkSettings Keys(string keys) => new() { Type = SlotLinkSettings.KeysType, Label = keys, Keys = keys };

    private static PresetSettings Set(string name, int? key = null, params SlotLinkSettings[] links) => new()
    {
        Name = name,
        Key = key is { } value ? new SlotKeySettings { Vk = value } : null,
        Slots = [.. links.Select((link, index) => new SlotSettings { No = index + 1, Link = link })],
    };

    /// <summary>첫 세트를 편집한다.</summary>
    private static (SlotListViewModel Slots, PresetListViewModel Presets) Create(PresetSettings[] sets, params SlotSettings[] saved)
    {
        var slots = new SlotListViewModel(saved, NullLog.Instance);
        return (slots, new PresetListViewModel(sets, slots, _ => true));
    }
}

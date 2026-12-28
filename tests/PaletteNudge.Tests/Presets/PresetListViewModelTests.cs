using System.IO;
using PaletteNudge.Logging;
using PaletteNudge.Presets;
using PaletteNudge.Settings;
using PaletteNudge.Slots;

namespace PaletteNudge.Tests.Presets;

/// <summary>세트 자동 저장, 편집할 세트 고르기, 만들기, 이름 변경, 삭제(preset FR-011~013).</summary>
public sealed class PresetListViewModelTests : IDisposable
{
    private const int F5 = 0x74;

    private readonly string _root = Directory.CreateTempSubdirectory("paletteNudge-test-").FullName;
    private readonly LogService _log;
    private readonly List<string> _asked = [];
    private bool _answer = true;

    public PresetListViewModelTests() => _log = new LogService(_root);

    public void Dispose()
    {
        Assert.True(_log.Close(TimeSpan.FromSeconds(30)));
        Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public void 연결을_바꾸면_지금_세트에만_바로_저장하고_바로_실행_키의_연결은_그대로다()
    {
        var slots = Slots(new SlotSettings { No = 1, Key = new SlotKeySettings { Vk = F5 }, Link = Feature("F1", "저장") });
        var presets = Create(slots, "A", Set("A", Feature("F1", "저장")), Set("B", Feature("F2", "자")));
        var changed = 0;
        presets.Changed += (_, _) =>
        {
            changed++;
            Assert.Equal(slots.LinksToSettings(), presets.Saved[0].Slots);
        };

        slots.Slots[0].Label = "내 이름";
        Assert.Equal("내 이름", presets.Saved[0].Slots[0].Link?.Label);
        slots.Unlink(slots.Slots[0]);

        Assert.Null(presets.Saved[0].Slots[0].Link);
        Assert.Equal("F1", slots.DirectKeys[0].Link?.FeatureId);
        Assert.All(presets.Saved[0].Slots, slot => Assert.Null(slot.Key));
        Assert.Equal("F2", presets.Saved[1].Slots[0].Link?.FeatureId);
        Assert.Equal(2, changed);
        Assert.Empty(_asked);
    }

    [Fact]
    public void 편집할_세트를_바꾸면_슬롯만_바뀌고_저장할_값과_바로_실행_키는_그대로다()
    {
        var slots = Slots(new SlotSettings { No = 1, Key = new SlotKeySettings { Vk = F5 }, Link = Feature("F1", "저장") });
        var presets = Create(slots, "A", Set("A", Feature("F1", "저장")), Set("B", null, Feature("F2", "자")));
        var changed = 0;
        presets.Changed += (_, _) => changed++;
        var saved = presets.Saved.ToList();

        Assert.True(presets.Apply("B"));
        Assert.True(presets.Apply("B"));
        Assert.False(presets.Apply("없는 세트"));

        Assert.Equal((null, "F2", F5), (slots.Slots[0].Link, slots.Slots[1].Link?.FeatureId, slots.DirectKeys[0].Key.VirtualKey));
        Assert.Equal("F1", slots.DirectKeys[0].Link?.FeatureId);
        Assert.Equal(saved, presets.Saved);
        Assert.Equal(("B", "B", 0), (presets.CurrentName, presets.Current?.Name, changed));
        Assert.Equal("F1", presets.Saved[0].Slots[0].Link?.FeatureId);
        Assert.Empty(_asked);
    }

    [Fact]
    public void 처음에는_첫_세트를_편집하고_창을_다시_열면_첫_세트로_돌아가며_적던_이름은_버린다()
    {
        var slots = Slots();
        var presets = new PresetListViewModel([Set("A", Feature("F1", "저장")), Set("B")], slots, Confirm);
        Assert.Equal(("A", "F1", ""), (presets.CurrentName, slots.Slots[0].Link?.FeatureId, presets.MessageText));

        presets.Apply("B");
        presets.StartRename();
        presets.NameText = "적던 이름";
        presets.SelectFirst();

        Assert.Equal(("A", "F1", ""), (presets.CurrentName, slots.Slots[0].Link?.FeatureId, presets.MessageText));
        Assert.Equal((false, "A"), (presets.IsRenaming, presets.NameText));
    }

    [Fact]
    public void 새_세트는_쓰지_않은_가장_작은_번호의_빈_세트이고_지금_세트가_된다()
    {
        var slots = Slots(new SlotSettings { No = 1, Link = Feature("F1", "저장") });
        var presets = Create(slots, "세트 1", Set("세트 1", Feature("F1", "저장")), Set("세트 3"));

        presets.Add();

        Assert.Equal(["세트 1", "세트 3", "세트 2"], presets.Names);
        Assert.Equal(("세트 2", "세트 2", "3/20"), (presets.CurrentName, presets.NameText, presets.CountText));
        Assert.All(slots.Slots, slot => Assert.Null(slot.Link));
        Assert.Equal("F1", presets.Saved[0].Slots[0].Link?.FeatureId);
    }

    [Theory]
    [InlineData(20)]
    [InlineData(21)]
    public void 스무_개_이상이면_새_세트를_만들지_않고_이유를_보인다(int count)
    {
        var presets = Create(Slots(), "P1", [.. Enumerable.Range(1, count).Select(number => Set($"P{number}"))]);

        presets.Add();

        Assert.False(presets.CanAdd);
        Assert.Equal(count, presets.Saved.Count);
        Assert.Equal("세트는 20개까지 만들 수 있습니다. 쓰지 않는 세트를 삭제해 주세요", presets.LimitText);
    }

    [Theory]
    [InlineData("", "이름은 1~20자로 적어 주세요")]
    [InlineData("   ", "이름은 1~20자로 적어 주세요")]
    [InlineData("이름이스무자를넘는아주긴프리셋이름입니다요", "이름은 1~20자로 적어 주세요")]
    [InlineData(" B ", "같은 이름의 세트가 있습니다: B")]
    public void 쓸_수_없는_이름으로는_바꾸지_않고_이유를_보인다(string name, string message)
    {
        var presets = Create(Slots(), "A", Set("A"), Set("B"));

        presets.NameText = name;
        presets.Rename();

        Assert.Equal(["A", "B"], presets.Names);
        Assert.Equal(message, presets.MessageText);
    }

    [Fact]
    public void 이름을_바꿔도_순서와_줄은_그대로다()
    {
        var presets = Create(Slots(), "A", Set("A"), Set("B"));
        var row = presets.Current;

        presets.NameText = " 스케치 ";
        presets.Rename();

        Assert.Equal(["스케치", "B"], presets.Names);
        Assert.Equal(("스케치", "스케치"), (presets.CurrentName, row?.Name));
        Assert.Same(row, presets.Current);
    }

    [Theory]
    [InlineData("A", "B")]
    [InlineData("B", "C")]
    [InlineData("C", "B")]
    public void 지금_세트를_지우면_다음_세트나_마지막이면_이전_세트로_바뀐다(string deleted, string next)
    {
        var slots = Slots(new SlotSettings { No = 1, Link = Feature(deleted, deleted) });
        var presets = Create(slots, deleted, Set("A", Feature("A", "A")), Set("B", Feature("B", "B")), Set("C", Feature("C", "C")));

        _answer = false;
        presets.Delete();
        Assert.Equal((3, deleted), (presets.Saved.Count, presets.CurrentName));
        _answer = true;
        presets.Delete();

        Assert.Equal($"세트 \"{deleted}\"을(를) 삭제할까요? 이 세트의 슬롯 연결과 세트 키도 함께 사라집니다", _asked[^1]);
        Assert.DoesNotContain(deleted, presets.Names);
        Assert.Equal((next, next, next), (presets.CurrentName, presets.Current?.Name, slots.Slots[0].Link?.FeatureId));
        Assert.All(presets.Saved, preset => Assert.Equal(preset.Name, preset.Slots[0].Link?.FeatureId));
    }

    [Fact]
    public void 하나뿐인_세트는_지우지_않고_이유를_보인다()
    {
        var presets = Create(Slots(), "A", Set("A"));

        presets.Delete();

        Assert.False(presets.CanDelete);
        Assert.Single(presets.Saved);
        Assert.Empty(_asked);
        Assert.Equal("세트가 하나뿐이면 삭제할 수 없습니다", presets.StatusText);
    }

    [Fact]
    public void 이전과_다음은_만든_순서로_넘어가고_끝에서_이어지며_하나뿐이면_바뀌지_않는다()
    {
        var presets = Create(Slots(), "A", Set("A"), Set("B"), Set("C"));
        var visited = new List<string>();
        foreach (var step in new[] { 1, 1, 1, -1, -1 })
        {
            presets.Move(step);
            visited.Add(presets.CurrentName);
        }

        Assert.Equal(["B", "C", "A", "C", "B"], visited);
        Assert.True(presets.CanMove);

        var single = Create(Slots(), "A", Set("A"));
        var changed = 0;
        single.Changed += (_, _) => changed++;
        single.Move(1);
        single.Move(-1);
        Assert.Equal((false, "A", 0), (single.CanMove, single.CurrentName, changed));
    }

    [Fact]
    public void 이름_입력칸은_쓸_수_없는_이름이면_남고_바꾸거나_취소하거나_세트를_바꾸면_닫힌다()
    {
        var presets = Create(Slots(), "A", Set("A"), Set("B"));

        presets.StartRename();
        presets.NameText = "B";
        presets.Rename();
        Assert.Equal((true, "B", "같은 이름의 세트가 있습니다: B"), (presets.IsRenaming, presets.NameText, presets.StatusText));
        presets.CancelRename();
        Assert.Equal((false, "A", ""), (presets.IsRenaming, presets.NameText, presets.StatusText));

        presets.StartRename();
        presets.Rename();
        Assert.Equal((false, "A"), (presets.IsRenaming, presets.CurrentName));
        presets.StartRename();
        presets.NameText = "선화";
        presets.Rename();
        Assert.Equal((false, "선화"), (presets.IsRenaming, presets.CurrentName));

        presets.StartRename();
        presets.NameText = "적던 이름";
        presets.Apply("B");
        Assert.Equal((false, "B"), (presets.IsRenaming, presets.NameText));
        Assert.Equal(["선화", "B"], presets.Names);
    }

    private static PresetSettings Set(string name, params SlotLinkSettings?[] links) =>
        new() { Name = name, Slots = [.. links.Select((link, index) => new SlotSettings { No = index + 1, Link = link })] };

    private static SlotLinkSettings Feature(string id, string name) =>
        new() { Type = SlotLinkSettings.FeatureType, FeatureId = id, Label = name, SubtoolName = name };

    private SlotListViewModel Slots(params SlotSettings[] saved) => new(saved, _log);

    private PresetListViewModel Create(SlotListViewModel slots, string current, params PresetSettings[] saved)
    {
        var presets = new PresetListViewModel(saved, slots, Confirm);
        Assert.True(presets.Apply(current));
        return presets;
    }

    private bool Confirm(string message)
    {
        _asked.Add(message);
        return _answer;
    }
}

using System.IO;
using PaletteNudge.Logging;
using PaletteNudge.Presets;
using PaletteNudge.Settings;
using PaletteNudge.Slots;

namespace PaletteNudge.Tests.Presets;

/// <summary>프리셋 저장, 적용, 이름 변경, 삭제(preset FR-011~013).</summary>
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
        _log.Dispose();
        Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public void 지금_연결을_슬롯_키_없이_저장하고_적용_중으로_보인다()
    {
        var slots = Slots(new SlotSettings { No = 1, Key = new SlotKeySettings { Vk = F5 }, Link = Feature("F1", "저장") });
        var presets = Create(slots);
        var changed = 0;
        presets.Changed += (_, _) => changed++;

        presets.NameText = " 채색 ";
        presets.Save();

        var saved = Assert.Single(presets.Saved);
        Assert.Equal("채색", saved.Name);
        Assert.Equal([1, 2, 3, 4, 5, 6, 7, 8], saved.Slots.Select(slot => slot.No));
        Assert.All(saved.Slots, slot => Assert.Null(slot.Key));
        Assert.Equal("F1", saved.Slots[0].Link?.FeatureId);
        Assert.Equal(("채색", "적용 중", 1, "1/20"), (presets.ActiveName, presets.Presets[0].State, changed, presets.CountText));
        Assert.Equal("\"채색\"에 지금 연결을 저장했습니다", presets.MessageText);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("이름이스무자를넘는아주긴프리셋이름입니다요")]
    public void 이름은_1에서_20자다(string name)
    {
        var presets = Create(Slots());
        presets.NameText = name;

        presets.Save();

        Assert.False(presets.CanSave);
        Assert.Empty(presets.Saved);
        Assert.Equal("이름은 1~20자로 적어 주세요", presets.MessageText);
    }

    [Fact]
    public void 같은_이름은_덮어쓸지_묻고_아니오면_그대로_둔다()
    {
        var slots = Slots(new SlotSettings { No = 1, Link = Feature("F1", "저장") });
        var presets = Create(slots);
        presets.NameText = "채색";
        presets.Save();
        slots.Unlink(slots.Slots[0]);

        _answer = false;
        presets.Save();
        Assert.Equal("F1", presets.Saved[0].Slots[0].Link?.FeatureId);
        _answer = true;
        presets.Save();

        Assert.Equal(["같은 이름의 프리셋 \"채색\"이(가) 있습니다. 지금 연결로 덮어쓸까요?", "같은 이름의 프리셋 \"채색\"이(가) 있습니다. 지금 연결로 덮어쓸까요?"], _asked);
        Assert.Null(Assert.Single(presets.Saved).Slots[0].Link);
    }

    [Fact]
    public void 스무_개를_넘겨_저장하지_않지만_있는_이름은_덮어쓴다()
    {
        var saved = Enumerable.Range(1, 20).Select(number => new PresetSettings { Name = $"P{number}" }).ToList();
        var presets = new PresetListViewModel(saved, null, Slots(), Confirm);

        presets.NameText = "P21";
        presets.Save();
        Assert.Equal("프리셋은 20개까지 저장할 수 있습니다. 쓰지 않는 프리셋을 지워 주세요", presets.MessageText);
        presets.NameText = "P3";
        presets.Save();

        Assert.Equal(20, presets.Saved.Count);
        Assert.Equal("P3", presets.ActiveName);
    }

    [Fact]
    public void 적용하면_연결을_바꾸고_슬롯_키는_그대로_두며_저장하지_않은_연결이면_먼저_묻는다()
    {
        var preset = new PresetSettings { Name = "선화", Slots = [new SlotSettings { No = 2, Link = Feature("F2", "자에 스냅") }] };
        var slots = Slots(new SlotSettings { No = 1, Key = new SlotKeySettings { Vk = F5 }, Link = Feature("F1", "저장") });
        var presets = new PresetListViewModel([preset], null, slots, Confirm);

        _answer = false;
        Assert.False(presets.Apply("선화"));
        Assert.Equal("F1", slots.Slots[0].Link?.FeatureId);
        _answer = true;
        Assert.True(presets.Apply("선화"));

        Assert.Equal("지금 슬롯 연결은 프리셋으로 저장되어 있지 않습니다. \"선화\"을(를) 적용하면 지금 연결이 바뀝니다. 적용할까요?", _asked[0]);
        Assert.Equal((null, "F2", F5), (slots.Slots[0].Link, slots.Slots[1].Link?.FeatureId, slots.Slots[0].VirtualKey));
        Assert.Equal(("선화", "적용 중"), (presets.ActiveName, presets.Presets[0].State));
        Assert.True(_log.Close(TimeSpan.FromSeconds(30)));
        Assert.Contains("\"by\":\"preset\"", File.ReadAllText(Assert.Single(Directory.GetFiles(_root))));
    }

    [Fact]
    public void 지금_연결이_어느_프리셋과_같으면_묻지_않고_적용한_뒤_연결을_바꾸면_바뀐_연결이_있다고_보인다()
    {
        var slots = Slots();
        var presets = Create(slots);
        presets.NameText = "빈 슬롯";
        presets.Save();
        var other = new PresetSettings { Name = "선화", Slots = [new SlotSettings { No = 1, Link = Feature("F2", "자에 스냅") }] };
        presets = new PresetListViewModel([.. presets.Saved, other], "빈 슬롯", slots, Confirm);

        Assert.True(presets.Apply("선화"));
        slots.Slots[0].Label = "자";

        Assert.Empty(_asked);
        Assert.Equal("적용 중 · 그 뒤에 바꾼 연결 있음", presets.Presets[1].State);
        Assert.Equal("", presets.Presets[0].State);
    }

    [Fact]
    public void 이름을_바꾸면_적용_중인_이름도_바뀌고_다른_프리셋과_같은_이름이면_바꾸지_않는다()
    {
        var presets = new PresetListViewModel([new PresetSettings { Name = "A" }, new PresetSettings { Name = "B" }], "A", Slots(), Confirm);
        var first = presets.Presets[0];

        presets.Selected = first;
        Assert.Equal("A", presets.NameText);
        presets.NameText = "B";
        presets.RenameSelected();
        Assert.Equal("같은 이름의 프리셋이 있습니다: B", presets.MessageText);
        presets.NameText = "스케치";
        presets.RenameSelected();

        Assert.Equal(["스케치", "B"], presets.Names);
        Assert.Equal(("스케치", "스케치"), (presets.ActiveName, first.Name));
        Assert.Same(first, presets.Selected);
    }

    [Fact]
    public void 적용_중인_프리셋을_지워도_연결은_그대로_두고_아니오면_지우지_않는다()
    {
        var slots = Slots(new SlotSettings { No = 1, Link = Feature("F1", "저장") });
        var presets = Create(slots);
        presets.NameText = "채색";
        presets.Save();
        presets.Selected = presets.Presets[0];

        _answer = false;
        presets.DeleteSelected();
        Assert.Single(presets.Saved);
        _answer = true;
        presets.DeleteSelected();

        Assert.Equal("프리셋 \"채색\"을(를) 지울까요? 슬롯 연결은 그대로 둡니다", _asked[^1]);
        Assert.Empty(presets.Saved);
        Assert.Empty(presets.Presets);
        Assert.Equal((null, null, false), (presets.ActiveName, presets.Selected, presets.CanChangeSelected));
        Assert.Equal("F1", slots.Slots[0].Link?.FeatureId);
    }

    [Fact]
    public void 설정_파일의_겹치거나_빈_이름과_스무_개_넘는_프리셋은_앞의_것만_쓰고_없는_적용_이름은_버린다()
    {
        var saved = new List<PresetSettings> { new() { Name = "" }, new() { Name = "A" }, new() { Name = "A" } };
        saved.AddRange(Enumerable.Range(1, 25).Select(number => new PresetSettings { Name = $"P{number}" }));

        var presets = new PresetListViewModel(saved, "없는 프리셋", Slots(), Confirm);

        Assert.Equal(20, presets.Saved.Count);
        Assert.Equal("A", presets.Names[0]);
        Assert.Null(presets.ActiveName);
    }

    private static SlotLinkSettings Feature(string id, string name) =>
        new() { Type = SlotLinkSettings.FeatureType, FeatureId = id, Label = name, SubtoolName = name };

    private SlotListViewModel Slots(params SlotSettings[] saved) => new(saved, _log);

    private PresetListViewModel Create(SlotListViewModel slots) => new([], null, slots, Confirm);

    private bool Confirm(string message)
    {
        _asked.Add(message);
        return _answer;
    }
}

using System.IO;
using PaletteNudge.Logging;
using PaletteNudge.Presets;
using PaletteNudge.Settings;
using PaletteNudge.Slots;
using PaletteNudge.Strings;

namespace PaletteNudge.Tests.Presets;

/// <summary>세트 내보내기와 가져오기(settings-storage FR-015).</summary>
public sealed class PresetFileTests : IDisposable
{
    private const int F5 = 0x74;

    private readonly string _root = Directory.CreateTempSubdirectory("paletteNudge-test-").FullName;

    private string FilePath => Path.Combine(_root, "sets.json");

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void 내보낸_파일에는_슬롯_키가_없고_읽으면_이름과_연결이_그대로다()
    {
        var preset = Set("스케치", Link("F1", "저장"));
        preset = preset with { Slots = [preset.Slots[0] with { Key = new SlotKeySettings { Vk = F5, Name = "F5" } }] };

        PresetFile.Write(FilePath, [preset, Set("빈 세트")]);

        var text = File.ReadAllText(FilePath);
        Assert.Contains("스케치", text);
        Assert.DoesNotContain("\"key\"", text);
        Assert.DoesNotContain("F5", text);
        var read = PresetFile.Read(FilePath);
        Assert.Equal("", read.Problem);
        Assert.Equal(["스케치", "빈 세트"], read.Presets.Select(set => set.Name));
        Assert.Equal(Link("F1", "저장"), read.Presets[0].Slots[0].Link);
        Assert.All(read.Presets[1].Slots, slot => Assert.Null(slot.Link));
    }

    [Fact]
    public void 쓸_수_없는_연결이_남은_세트도_내보낸_파일을_다시_읽을_수_있다()
    {
        PresetFile.Write(FilePath, [new PresetSettings
        {
            Name = "A",
            Slots = [new SlotSettings { No = 9 }, new SlotSettings { No = 1, Link = new SlotLinkSettings { Type = "모름" } }, null!],
        }]);

        var read = PresetFile.Read(FilePath);

        Assert.Equal("", read.Problem);
        Assert.All(Assert.Single(read.Presets).Slots, slot => Assert.Null(slot.Link));
    }

    [Fact]
    public void 파일에_슬롯_키와_경로가_있어도_읽지_않는다()
    {
        File.WriteAllText(FilePath, """
            {
              "format": "paletteNudge-sets", "version": 1,
              "csp": { "exePath": "C:\\CSP.exe" }, "quickSlotKey": { "vk": 116 },
              "sets": [{ "name": "A", "slots": [{ "no": 2, "key": { "vk": 116, "name": "F5" }, "link": { "type": "feature", "featureId": "F1" } }] }]
            }
            """);

        var slot = Assert.Single(Assert.Single(PresetFile.Read(FilePath).Presets).Slots);

        Assert.Equal((2, "F1"), (slot.No, slot.Link?.FeatureId));
        Assert.Null(slot.Key);
    }

    [Theory]
    [InlineData("글자")]
    [InlineData("null")]
    [InlineData("""{ "version": 2, "presets": [{ "name": "A" }] }""")]
    [InlineData("""{ "format": "paletteNudge-sets", "version": 0, "sets": [{ "name": "A" }] }""")]
    [InlineData("""{ "format": "paletteNudge-sets", "version": 1, "sets": [] }""")]
    [InlineData("""{ "format": "paletteNudge-sets", "version": 1, "sets": [null] }""")]
    [InlineData("""{ "format": "paletteNudge-sets", "version": 1, "sets": [{ "name": " " }] }""")]
    [InlineData("""{ "format": "paletteNudge-sets", "version": 1, "sets": [{ "name": "123456789012345678901" }] }""")]
    [InlineData("""{ "format": "paletteNudge-sets", "version": 1, "sets": [{ "name": "A", "slots": [null] }] }""")]
    [InlineData("""{ "format": "paletteNudge-sets", "version": 1, "sets": [{ "name": "A", "slots": [{ "no": 9 }] }] }""")]
    [InlineData("""{ "format": "paletteNudge-sets", "version": 1, "sets": [{ "name": "A", "slots": [{ "no": 1 }, { "no": 1 }] }] }""")]
    [InlineData("""{ "format": "paletteNudge-sets", "version": 1, "sets": [{ "name": "A" }, { "name": "B", "slots": [{ "no": 1, "link": { "type": "x" } }] }] }""")]
    public void 형식이_틀리면_하나도_돌려주지_않고_이유를_알린다(string text)
    {
        File.WriteAllText(FilePath, text);

        var read = PresetFile.Read(FilePath);

        Assert.Empty(read.Presets);
        Assert.Equal(Ui.Get("presetFile.badFormat"), read.Problem);
    }

    [Fact]
    public void 더_새로운_형식과_읽지_못한_파일은_다른_이유를_알린다()
    {
        File.WriteAllText(FilePath, """{ "format": "paletteNudge-sets", "version": 2, "sets": [] }""");

        Assert.Equal(Ui.Get("presetFile.newer"), PresetFile.Read(FilePath).Problem);
        Assert.Equal(Ui.Get("presetFile.readFailed"), PresetFile.Read(Path.Combine(_root, "없음.json")).Problem);
    }

    [Fact]
    public void 가져오면_목록_끝에_더하고_지금_세트와_슬롯은_그대로다()
    {
        using var log = new LogService(Path.Combine(_root, "logs"));
        var slots = new SlotListViewModel([new SlotSettings { No = 1, Key = new SlotKeySettings { Vk = F5 }, Link = Link("F1", "저장") }], log);
        var presets = new PresetListViewModel([Set("A", Link("F1", "저장"))], "A", slots, _ => true);
        var before = presets.Saved[0];
        var changed = 0;
        presets.Changed += (_, _) => changed++;

        Assert.Equal(3, presets.Import([Set("A", Link("F2", "자")), Set("A"), Set("B")]));
        Assert.Equal(0, presets.Import([]));

        Assert.Equal(["A", "A 2", "A 3", "B"], presets.Names);
        Assert.Equal(presets.Names, presets.Presets.Select(row => row.Name));
        Assert.Equal(("A", 1), (presets.ActiveName, changed));
        Assert.Same(before, presets.Saved[0]);
        Assert.Equal(("F1", F5), (slots.Slots[0].Link?.FeatureId, slots.Slots[0].VirtualKey));
        Assert.Equal("F2", presets.Saved[1].Slots[0].Link?.FeatureId);
    }

    [Theory]
    [InlineData("12345678901234567890", "123456789012345678 2")]
    [InlineData("12345678901234567 90", "12345678901234567 2")]
    [InlineData("12345678901234567😀9", "12345678901234567 2")]
    public void 번호를_붙여도_20자를_넘지_않고_글자를_반으로_자르지_않는다(string name, string expected)
    {
        using var log = new LogService(Path.Combine(_root, "logs"));
        var presets = new PresetListViewModel([Set(name)], name, new SlotListViewModel([], log), _ => true);

        presets.Import([Set(name)]);

        Assert.Equal(expected, presets.Names[1]);
        Assert.True(PresetListViewModel.IsValidName(presets.Names[1]));
    }

    [Fact]
    public void 남은_자리만큼만_고를_수_있고_풀면_다른_것을_고를_수_있다()
    {
        var choice = new PresetImportViewModel([Set("A"), Set("B"), Set("C")], 2);

        Assert.Equal(["A", "B"], choice.Selected.Select(set => set.Name));
        Assert.Equal(Ui.Format("presetImport.limit", 20, 2), choice.LimitText);
        Assert.False(choice.Rows[2].CanChange);
        choice.Rows[2].IsChecked = true;
        Assert.False(choice.Rows[2].IsChecked);

        choice.Rows[0].IsChecked = false;
        choice.Rows[2].IsChecked = true;

        Assert.Equal(["B", "C"], choice.Selected.Select(set => set.Name));
        Assert.Equal("", new PresetImportViewModel([Set("A")], 1).LimitText);
    }

    [Fact]
    public void 자리가_없으면_고를_수_없고_더하지도_않는다()
    {
        using var log = new LogService(Path.Combine(_root, "logs"));
        var saved = Enumerable.Range(1, PresetListViewModel.MaxCount + 1).Select(number => Set($"세트 {number}")).ToList();
        var presets = new PresetListViewModel(saved, "세트 1", new SlotListViewModel([], log), _ => true);
        var choice = new PresetImportViewModel([Set("A")], presets.Room);

        Assert.Equal((0, false), (presets.Room, choice.CanImport));
        Assert.Equal(0, presets.Import([Set("A")]));
        Assert.Equal(saved.Count, presets.Saved.Count);
    }

    private static PresetSettings Set(string name, params SlotLinkSettings?[] links) =>
        new() { Name = name, Slots = [.. links.Select((link, index) => new SlotSettings { No = index + 1, Link = link })] };

    private static SlotLinkSettings Link(string id, string name) =>
        new() { Type = SlotLinkSettings.FeatureType, FeatureId = id, Label = name, SubtoolName = name };
}

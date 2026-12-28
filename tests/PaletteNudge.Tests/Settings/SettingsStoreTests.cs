using System.IO;
using PaletteNudge.Settings;

namespace PaletteNudge.Tests.Settings;

public sealed class SettingsStoreTests : IDisposable
{
    private static readonly AppSettings Sample = new()
    {
        Csp = new CspSettings { ExePath = @"D:\그림 도구\CLIPStudioPaint.exe" },
        Slots = [new SlotSettings { No = 1, Key = new SlotKeySettings { Vk = 0x74, Name = "F5" } }, new SlotSettings { No = 2 }],
    };

    private readonly string _root = Directory.CreateTempSubdirectory("paletteNudge-test-").FullName;

    private string Folder => Path.Combine(_root, "paletteNudge");

    private string FilePath => Path.Combine(Folder, "settings.json");

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void 파일이_없으면_알림_없이_기본값으로_시작하고_파일을_만들지_않는다()
    {
        var store = new SettingsStore(Folder);

        Assert.Equal(new AppSettings(), store.Current);
        Assert.Equal("", store.LoadNotice);
        Assert.False(Directory.Exists(Folder));
    }

    [Fact]
    public void 저장한_값을_다시_읽고_임시_파일을_남기지_않는다()
    {
        Assert.True(new SettingsStore(Folder).Save(new AppSettings()));
        Assert.True(new SettingsStore(Folder).Save(Sample));

        var store = new SettingsStore(Folder);

        // 읽은 목록은 다른 객체라서 레코드끼리 비교하면 항상 다르다
        Assert.Equal(Sample.Slots, store.Current.Slots);
        Assert.Equal(Sample, store.Current with { Slots = Sample.Slots, Presets = Sample.Presets });
        Assert.Equal("", store.LoadNotice);
        Assert.Equal([FilePath], Directory.GetFiles(Folder));
        Assert.Contains("그림 도구", File.ReadAllText(FilePath));
    }

    [Theory]
    [InlineData("")]
    [InlineData("{ \"version\": 1, ")]
    [InlineData("null")]
    [InlineData("{ \"csp\": null }")]
    [InlineData("{ \"version\": 4, \"csp\": {} }")]
    [InlineData("{ \"version\": 0, \"csp\": {} }")]
    [InlineData("{ \"csp\": { \"exePath\": 3 } }")]
    public void 깨졌거나_더_새로운_버전의_파일은_보관하고_기본값으로_시작하며_알린다(string content)
    {
        Directory.CreateDirectory(Folder);
        File.WriteAllText(FilePath, content);

        var store = new SettingsStore(Folder);

        Assert.Equal(new AppSettings(), store.Current);
        var kept = Assert.Single(Directory.GetFiles(Folder));
        Assert.StartsWith("settings.json.bad-", Path.GetFileName(kept));
        Assert.Equal(content, File.ReadAllText(kept));
        Assert.Contains(Path.GetFileName(kept), store.LoadNotice);
        Assert.True(store.Save(Sample));
    }

    [Fact]
    public void 모르는_항목이_있거나_항목이_빠져도_읽는다()
    {
        Directory.CreateDirectory(Folder);
        File.WriteAllText(FilePath, "{ \"version\": 3, \"나중에 생긴 항목\": [1, 2] }");

        var store = new SettingsStore(Folder);

        Assert.Equal(new AppSettings(), store.Current);
        Assert.Equal("", store.LoadNotice);
    }

    [Fact]
    public void 파일에_남은_오버레이_항목은_버리고_나머지를_읽으며_다시_저장하지_않는다()
    {
        Directory.CreateDirectory(Folder);
        File.WriteAllText(FilePath, "{ \"version\": 3, \"overlay\": { \"enabled\": false, \"position\": { \"monitor\": \"A\", \"x\": 1, \"y\": 2 } }, \"theme\": \"darkGray\" }");

        var store = new SettingsStore(Folder);

        Assert.Equal(("", "darkGray"), (store.LoadNotice, store.Current.Theme));
        Assert.True(store.Save(store.Current));
        Assert.DoesNotContain("overlay", File.ReadAllText(FilePath));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void 버전이_낮은_파일은_옮기지_않고_보관한_뒤_새로_시작하며_알린다(int version)
    {
        Directory.CreateDirectory(Folder);
        var content = $"{{ \"version\": {version}, \"theme\": \"darkGray\", \"quickSlotKey\": {{ \"vk\": 117 }}, \"presets\": [{{ \"name\": \"A\" }}] }}";
        File.WriteAllText(FilePath, content);

        var store = new SettingsStore(Folder);

        Assert.Equal(new AppSettings(), store.Current);
        Assert.True(store.IsNew);
        var kept = Assert.Single(Directory.GetFiles(Folder));
        Assert.StartsWith("settings.json.v2-", Path.GetFileName(kept));
        Assert.Equal(content, File.ReadAllText(kept));
        Assert.Equal($"이전 버전의 설정 파일이라 새로 시작했습니다. 이전 파일은 {Path.GetFileName(kept)}(으)로 보관했습니다", store.LoadNotice);
        Assert.True(store.Save(Sample));
        Assert.Contains("\"version\": 3", File.ReadAllText(FilePath));
        Assert.Equal("", new SettingsStore(Folder).LoadNotice);
    }

    [Fact]
    public void 버전이_낮은_파일을_보관하지_못하면_덮어쓰지_않는다()
    {
        Directory.CreateDirectory(Folder);
        File.WriteAllText(FilePath, "{ \"version\": 2 }");

        SettingsStore store;
        using (new FileStream(FilePath, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            store = new SettingsStore(Folder);
        }

        Assert.Contains("저장하지 않습니다", store.LoadNotice);
        Assert.False(store.Save(Sample));
        Assert.Equal("{ \"version\": 2 }", File.ReadAllText(FilePath));
    }

    [Fact]
    public void 파일이_없거나_읽지_못하면_처음_상태이고_정상으로_읽으면_세트가_없어도_아니다()
    {
        Assert.True(new SettingsStore(Folder).IsNew);

        Assert.True(new SettingsStore(Folder).Save(new AppSettings()));
        Assert.False(new SettingsStore(Folder).IsNew);

        File.WriteAllText(FilePath, "{");
        Assert.True(new SettingsStore(Folder).IsNew);
    }

    [Fact]
    public void 세트와_세트_키를_저장하고_다시_읽는다()
    {
        var link = new SlotLinkSettings { Type = "feature", FeatureId = "F0005", Label = "저장", SubtoolName = "저장" };
        var settings = new AppSettings
        {
            Presets = [new PresetSettings { Name = "채색", Key = new SlotKeySettings { Vk = 0x75, Name = "F6" }, Slots = [new SlotSettings { No = 1, Link = link }] }],
        };

        Assert.True(new SettingsStore(Folder).Save(settings));

        var read = new SettingsStore(Folder).Current;
        var preset = Assert.Single(read.Presets);
        Assert.Equal(new SlotKeySettings { Vk = 0x75, Name = "F6" }, preset.Key);
        Assert.Equal(("채색", link, null), (preset.Name, Assert.Single(preset.Slots).Link, preset.Slots[0].Key));
    }

    [Fact]
    public void 있는데_읽지_못하면_없는_것으로_보지_않는다()
    {
        // 같은 이름의 폴더는 File.Exists가 false지만 파일이 없는 것과는 다르다
        Directory.CreateDirectory(FilePath);

        Assert.NotEqual("", new SettingsStore(Folder).LoadNotice);
    }

    [Fact]
    public void 읽을_수도_보관할_수도_없으면_덮어쓰지_않는다()
    {
        new SettingsStore(Folder).Save(Sample);
        var before = File.ReadAllBytes(FilePath);

        SettingsStore store;
        using (new FileStream(FilePath, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            store = new SettingsStore(Folder);
        }

        Assert.Contains("저장하지 않습니다", store.LoadNotice);
        Assert.False(store.Save(new AppSettings()));
        Assert.Equal(before, File.ReadAllBytes(FilePath));
    }

    [Fact]
    public void 초기화하면_파일을_보관하고_그_뒤의_저장이_설정을_되살리지_않는다()
    {
        var store = new SettingsStore(Folder);
        store.Save(Sample);
        var before = File.ReadAllBytes(FilePath);

        Assert.True(store.TryReset());
        Assert.True(store.Save(Sample));

        var kept = Assert.Single(Directory.GetFiles(Folder));
        Assert.StartsWith("settings.json.reset-", Path.GetFileName(kept));
        Assert.Equal(before, File.ReadAllBytes(kept));
        Assert.Equal(new AppSettings(), new SettingsStore(Folder).Current);
    }

    [Fact]
    public void 저장한_적이_없으면_보관할_파일_없이_초기화한다()
    {
        Assert.True(new SettingsStore(Folder).TryReset());
        Assert.False(Directory.Exists(Folder));
    }

    [Fact]
    public void 보관하지_못하면_초기화하지_않고_계속_저장한다()
    {
        var store = new SettingsStore(Folder);
        store.Save(new AppSettings());

        using (new FileStream(FilePath, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            Assert.False(store.TryReset());
        }

        Assert.True(store.Save(Sample));
        Assert.Equal([FilePath], Directory.GetFiles(Folder));
        Assert.Equal(Sample.Csp, new SettingsStore(Folder).Current.Csp);
    }

    [Fact]
    public void 저장에_실패하면_알리고_이전_파일과_바꾼_값을_지킨다()
    {
        var store = new SettingsStore(Folder);
        store.Save(new AppSettings());
        var before = File.ReadAllBytes(FilePath);

        using (new FileStream(FilePath, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            Assert.False(store.Save(Sample));
        }

        Assert.Equal(Sample, store.Current);
        Assert.Equal(before, File.ReadAllBytes(FilePath));
    }
}

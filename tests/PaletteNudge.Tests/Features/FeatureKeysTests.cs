using System.IO;
using PaletteNudge.Features;
using PaletteNudge.Relay;
using PaletteNudge.Tests.Tools;
using PaletteNudge.Tools;

namespace PaletteNudge.Tests.Features;

/// <summary>기능 DB의 단축키 기능을 사용자 CSP의 단축키로 바꾸기(D14).</summary>
public sealed class FeatureKeysTests : IDisposable
{
    private const int Alt = 1;
    private const int Shift = 2;
    private const int Ctrl = 4;

    private static readonly FeatureItem Save = Shortcut("filesave", "Ctrl+S");
    private static readonly FeatureItem SaveAs = Shortcut("filesaveas", "Shift+Alt+S", "Ctrl+Shift+S");

    private readonly string _root = Directory.CreateTempSubdirectory("paletteNudge-test-").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void 사용자가_CSP에서_바꾼_단축키를_기본_단축키보다_먼저_쓴다()
    {
        var keys = Keys(new MenuShortcut("filesave", "F7", Ctrl | Alt));

        var result = keys.Resolve(Save);

        Assert.Equal(("Ctrl+Alt+F7", ""), (result.Keys?.Text, result.Problem));
        Assert.False(keys.UsesDefaults);
    }

    [Fact]
    public void 사용자의_CSP에_단축키가_없으면_기본_단축키가_있어도_고를_수_없다()
    {
        var result = Keys(new MenuShortcut("fileopen", "O", Ctrl)).Resolve(Save);

        Assert.Equal((null, "단축키 없음"), (result.Keys, result.Problem));
    }

    [Fact]
    public void 단축키_파일을_읽지_못했으면_기본_단축키를_쓰고_수정키를_순서와_관계없이_읽는다()
    {
        var keys = new FeatureKeys(null, _ => null);

        Assert.True(keys.UsesDefaults);
        Assert.Equal("Shift+Alt+S", keys.Resolve(SaveAs).Keys?.Text);
        Assert.Equal("Ctrl+NUM +", keys.Resolve(Shortcut("viewzoomin", "Ctrl+NUM+")).Keys?.Text);
        Assert.Equal("단축키 없음", keys.Resolve(Shortcut("filenewfromclipboard")).Problem);
    }

    [Fact]
    public void 기호_키는_지금_키보드_배열에서_그_글자를_입력하는_키로_보내고_모르는_글자면_보낼_수_없다고_알린다()
    {
        var keys = new FeatureKeys(
            [new MenuShortcut("toolsizeprevious", "[", 0), new MenuShortcut("viewrotateright", "~", 0)],
            key => key == 0xDB ? '[' : null);

        Assert.Equal((ushort)0xDB, keys.Resolve(Shortcut("toolsizeprevious")).Keys?.VirtualKey);
        Assert.Equal("단축키 ~: 앱이 보낼 수 없는 키", keys.Resolve(Shortcut("viewrotateright")).Problem);
    }

    [Theory]
    [InlineData("^", 0xDE)]
    [InlineData("@", 0xC0)]
    [InlineData(":", 0xBA)]
    public void Shift를_눌러야_나오는_기호는_일본어_키보드에서_그_글자가_적힌_키로_보낸다(string name, int expected)
    {
        MenuShortcut[] shortcuts = [new("viewreset", name, Ctrl)];

        // 한국어와 영문 배열에는 수정키 없이 이 글자를 입력하는 키가 없다
        var keys = new FeatureKeys(shortcuts, _ => null).Resolve(Shortcut("viewreset")).Keys;
        Assert.Equal((true, false, (ushort)expected), (keys?.Ctrl, keys?.Shift, keys?.VirtualKey));

        var onLayout = new FeatureKeys(shortcuts, key => key == 0xDC ? name[0] : null).Resolve(Shortcut("viewreset")).Keys;
        Assert.Equal((ushort)0xDC, onLayout?.VirtualKey);
    }

    [Fact]
    public void 단축키가_여럿이면_보낼_수_있는_첫_단축키를_쓴다()
    {
        var keys = new FeatureKeys(
            [new MenuShortcut("cut", "~", Ctrl), new MenuShortcut("cut", "F2", 0)],
            _ => null);

        Assert.Equal("F2", keys.Resolve(Shortcut("cut")).Keys?.Text);
    }

    [Fact]
    public void 단축키_기능은_기능_이름과_단계_하나로_키_순서를_만든다()
    {
        var (sequence, problem) = Keys(new MenuShortcut("filesave", "S", Ctrl)).ToSequence(Save with { Name = "저장" }, MacroDb);

        Assert.Equal(("저장", "feature", ""), (sequence?.Name, sequence?.LinkType, problem));
        Assert.Equal([(ushort)'S'], sequence!.VirtualKeys);
        Assert.Empty(sequence.Modifiers);
        Assert.Equal("Ctrl+S", sequence.StepsText);
        Assert.Equal([KeySequence.Ctrl], Assert.Single(sequence.Steps).Modifiers);
    }

    [Fact]
    public void 매크로는_단계마다_사용자의_단축키를_찾아_차례로_보낸다()
    {
        var keys = Keys(new MenuShortcut("selectall", "A", Ctrl), new MenuShortcut("copy", "C", Ctrl | Shift));

        var (sequence, problem) = keys.ToSequence(MacroDb.Find("M1")!, MacroDb);

        Assert.Equal("", problem);
        Assert.Equal(("모두 선택 후 복사", "feature", "M1"), (sequence!.Name, sequence.LinkType, sequence.TargetUuid));
        Assert.Equal(["Ctrl+A", "Ctrl+Shift+C", "Ctrl+A"], sequence.Steps.Select(step => step.Name));
        Assert.Equal([(ushort)'A', (ushort)'C', (ushort)'A'], sequence.VirtualKeys);
        Assert.Empty(sequence.Modifiers);
    }

    [Fact]
    public void 매크로의_한_단계라도_단축키가_없으면_그_단계와_이유를_알린다()
    {
        var (sequence, problem) = Keys(new MenuShortcut("selectall", "A", Ctrl)).ToSequence(MacroDb.Find("M1")!, MacroDb);

        Assert.Equal((null, "복사 단계: 단축키 없음"), (sequence, problem));
    }

    [Theory]
    [InlineData("M2", "기능 목록에 없는 매크로 단계: F9")]
    [InlineData("M3", "기능 목록에 없는 매크로 단계: M1")]
    [InlineData("M4", "매크로에 단계가 없음")]
    public void 매크로의_단계를_찾을_수_없거나_단계가_없으면_보낼_수_없다(string id, string expected)
    {
        var keys = Keys(new MenuShortcut("selectall", "A", Ctrl), new MenuShortcut("copy", "C", Ctrl));

        Assert.Equal((null, expected), keys.ToSequence(MacroDb.Find(id)!, MacroDb));
    }

    [Theory]
    [InlineData("N", 'N')]
    [InlineData("z", 'Z')]
    [InlineData("0", '0')]
    [InlineData("F1", 0x70)]
    [InlineData("F24", 0x87)]
    [InlineData("NUM5", 0x65)]
    [InlineData("NUM+", 0x6B)]
    [InlineData("NUM-", 0x6D)]
    [InlineData("DELETE", 0x2E)]
    [InlineData("BACKSPACE", 0x08)]
    [InlineData("PAGEUP", 0x21)]
    public void CSP_키_이름을_가상_키로_바꾼다(string name, int virtualKey) =>
        Assert.Equal((ushort)virtualKey, MenuKeyNames.ToVirtualKey(name, _ => null));

    [Theory]
    [InlineData("F25")]
    [InlineData("F0")]
    [InlineData("SPACEBAR")]
    [InlineData("")]
    public void 모르는_키_이름은_바꾸지_않는다(string name) => Assert.Null(MenuKeyNames.ToVirtualKey(name, _ => null));

    [Fact]
    public void 단축키_파일에서_단축키가_있는_행만_수정키와_함께_읽는다()
    {
        var path = Path.Combine(_root, "default.khc");
        FakeToolFile.CreateMenu(path, ("N", Ctrl), ("NULL", 0), ("F2", 0));

        var shortcuts = MenuShortcutReader.ReadAll(path);

        Assert.Equal([new MenuShortcut("command", "N", Ctrl), new MenuShortcut("command", "F2", 0)], shortcuts);
        Assert.Equal(["F2"], MenuShortcutReader.CommandsOf(shortcuts).Keys);
    }

    [Fact]
    public void 단축키_표가_없으면_CSP의_기본_단축키를_쓰고_표가_비었으면_읽지_못한_것으로_본다()
    {
        var folder = Directory.CreateTempSubdirectory("paletteNudge-test-").FullName;
        try
        {
            var clean = Path.Combine(folder, "clean.khc");
            FakeToolFile.CreateCleanMenu(clean);
            var shortcuts = MenuShortcutReader.ReadAll(clean);

            Assert.Equal("Ctrl+S", Keys([.. shortcuts]).Resolve(Shortcut("filesave")).Keys?.Text);
            Assert.Contains("F1", MenuShortcutReader.Read(clean));
            // 앱의 기준 키(F9~F24)는 CSP의 기본 단축키에 없다
            Assert.DoesNotContain(shortcuts, shortcut => KeyValueTable.BaseKeys.Any(key => key.Name == shortcut.KeyName));

            var empty = Path.Combine(folder, "empty.khc");
            FakeToolFile.CreateMenu(empty);
            Assert.Throws<InvalidDataException>(() => MenuShortcutReader.ReadAll(empty));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    private static readonly FeatureDb MacroDb = FeatureDb.FromText(
        "id,kind,stage,name,description,command,defaultKeys,steps\n"
        + "F1,shortcut,선택,모두 선택,,selectall,,\n"
        + "F2,shortcut,편집,복사,,copy,,\n"
        + "M1,macro,편집,모두 선택 후 복사,,,,F1;F2;F1\n"
        + "M2,macro,편집,없는 단계,,,,F1;F9\n"
        + "M3,macro,편집,매크로 안의 매크로,,,,M1\n"
        + "M4,macro,편집,빈 매크로,,,,\n");

    private static FeatureKeys Keys(params MenuShortcut[] shortcuts) => new(shortcuts, _ => null);

    private static FeatureItem Shortcut(string command, params string[] defaultKeys) =>
        new("F0", FeatureKind.Shortcut, "", command, "", command, defaultKeys, []);
}

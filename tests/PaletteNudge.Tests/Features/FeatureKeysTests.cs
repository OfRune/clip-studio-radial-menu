using System.IO;
using PaletteNudge.Features;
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
    public void 기호_키는_지금_키보드_배열에서_그_글자를_입력하는_키로_보내고_없으면_보낼_수_없다고_알린다()
    {
        // 영문 배열에서 [는 0xDB, ^는 Shift를 눌러야 입력되므로 수정키 없이 입력하는 키가 없다
        var keys = new FeatureKeys(
            [new MenuShortcut("toolsizeprevious", "[", 0), new MenuShortcut("viewrotateright", "^", 0)],
            key => key == 0xDB ? '[' : null);

        Assert.Equal((ushort)0xDB, keys.Resolve(Shortcut("toolsizeprevious")).Keys?.VirtualKey);
        Assert.Equal("단축키 ^: 앱이 보낼 수 없는 키", keys.Resolve(Shortcut("viewrotateright")).Problem);
    }

    [Fact]
    public void 단축키가_여럿이면_보낼_수_있는_첫_단축키를_쓴다()
    {
        var keys = new FeatureKeys(
            [new MenuShortcut("cut", "^", Ctrl), new MenuShortcut("cut", "F2", 0)],
            _ => null);

        Assert.Equal("F2", keys.Resolve(Shortcut("cut")).Keys?.Text);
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

    private static FeatureKeys Keys(params MenuShortcut[] shortcuts) => new(shortcuts, _ => null);

    private static FeatureItem Shortcut(string command, params string[] defaultKeys) =>
        new("F0", FeatureKind.Shortcut, "", command, "", command, defaultKeys, []);
}

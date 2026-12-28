using System.IO;
using System.Text;
using PaletteNudge.Features;

namespace PaletteNudge.Tests.Features;

/// <summary>기능 DB(D14, shortcut-mapping FR-003).</summary>
public sealed class FeatureDbTests : IDisposable
{
    private const string Header = "id,kind,stage,name,description,command,defaultKeys,steps\n";

    private readonly string _root = Directory.CreateTempSubdirectory("paletteNudge-test-").FullName;

    private string FilePath => Path.Combine(_root, FeatureDb.FileName);

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void 내장_기능_DB에는_CSP_5에_없는_것을_뺀_단축키_기능_522개가_들어_있다()
    {
        var items = FeatureDb.BuiltIn.Items;

        Assert.Equal(522, items.Count(item => item.Kind == FeatureKind.Shortcut));
        Assert.Equal(items.Count, items.Select(item => item.Id).Distinct().Count());
        Assert.All(items.Where(item => item.Kind == FeatureKind.Shortcut), item => Assert.NotEqual("", item.Command));
        var save = FeatureDb.BuiltIn.Find("F0005")!;
        Assert.Equal(("저장", "파일", "filesave", "Ctrl+S"), (save.Name, save.Stage, save.Command, save.DefaultKeys.Single()));
        Assert.Equal("", FeatureDb.BuiltIn.Problem);
        Assert.DoesNotContain(items, item => item.Command.Contains("gesture", StringComparison.OrdinalIgnoreCase) || item.Command == "applicationtabletonly");
    }

    [Fact]
    public void 내장_매크로는_57개이고_모든_단계가_내장_단축키_기능이다()
    {
        var macros = FeatureDb.BuiltIn.Items.Where(item => item.Kind == FeatureKind.Macro).ToList();

        Assert.Equal(57, macros.Count);
        Assert.All(macros, macro =>
        {
            Assert.NotEmpty(macro.Steps);
            Assert.All(macro.Steps, id => Assert.Equal(FeatureKind.Shortcut, FeatureDb.BuiltIn.Find(id)?.Kind));
        });
        // 후보 목록의 "손떨림 보정 늘리기 ×3"은 같은 단계를 세 번 적는다
        Assert.Equal(["F0455", "F0455", "F0455"], FeatureDb.BuiltIn.Find("F0567")!.Steps);
    }

    [Fact]
    public void 기본_단축키가_여럿이면_모두_읽고_없으면_비어_있다()
    {
        var db = FeatureDb.FromText(Header + "F1,shortcut,편집,잘라내기,,cut,Ctrl+X; F2,\nF2,shortcut,파일,클립보드에서 새 캔버스,,filenewfromclipboard,,\n");

        Assert.Equal(["Ctrl+X", "F2"], db.Find("F1")!.DefaultKeys);
        Assert.Empty(db.Find("F2")!.DefaultKeys);
    }

    [Fact]
    public void 같은_ID가_두_번_있거나_ID나_이름이_비었거나_종류를_모르면_앞의_것만_쓰고_건너뛴다()
    {
        var db = FeatureDb.FromText(
            Header
            + "F1,shortcut,파일,저장,,filesave,Ctrl+S,\n"
            + "F1,shortcut,파일,다른 저장,,filesaveas,,\n"
            + ",shortcut,파일,ID 없음,,filenew,,\n"
            + "F3,shortcut,파일,,,fileopen,,\n"
            + "F4,action,파일,모르는 종류,,x,,\n"
            + "F5,macro,확인,반전해서 보기,,,,F1;F1\n");

        Assert.Equal(["F1", "F5"], db.Items.Select(item => item.Id));
        Assert.Equal("저장", db.Find("F1")!.Name);
        Assert.Equal(FeatureKind.Macro, db.Find("F5")!.Kind);
        Assert.Equal(["F1", "F1"], db.Find("F5")!.Steps);
        Assert.Null(db.Find("F3"));
    }

    [Fact]
    public void 이름_설명_작업_단계로_찾고_비우면_모두_보인다()
    {
        var db = FeatureDb.FromText(
            Header
            + "F1,shortcut,파일,저장,작업 중인 파일을 저장한다.,filesave,,\n"
            + "F2,shortcut,레이어,새 레이어,레이어를 하나 더한다.,layernew,,\n");

        Assert.Equal(["F1"], db.Search(" 저장 ").Select(item => item.Id));
        Assert.Equal(["F2"], db.Search("더한다").Select(item => item.Id));
        Assert.Equal(["F2"], db.Search("레이어").Select(item => item.Id));
        Assert.Equal(2, db.Search("").Count);
    }

    [Fact]
    public void 실행_파일_옆의_파일이_없으면_내장_목록을_쓰고_있으면_그것을_쓴다()
    {
        Assert.Same(FeatureDb.BuiltIn, FeatureDb.Load(FilePath));

        File.WriteAllText(FilePath, Header + "F1,shortcut,파일,저장,,filesave,Ctrl+S,\n", new UTF8Encoding(true));
        var db = FeatureDb.Load(FilePath);

        Assert.Equal("", db.Problem);
        Assert.Equal(["F1"], db.Items.Select(item => item.Id));
    }

    [Theory]
    [InlineData("id,name\nF1,저장\n")]
    [InlineData("")]
    [InlineData("id,kind,stage,name,description,command,defaultKeys,steps\nF1,shortcut,파일,\"저장,,filesave,,\n")]
    public void 깨진_파일이면_내장_목록을_쓰고_이유를_남긴다(string text)
    {
        File.WriteAllText(FilePath, text, new UTF8Encoding(true));

        var db = FeatureDb.Load(FilePath);

        Assert.Equal("FormatException", db.Problem);
        Assert.Equal(FeatureDb.BuiltIn.Items, db.Items);
    }

    [Fact]
    public void UTF8이_아닌_파일은_깨진_파일로_본다()
    {
        File.WriteAllBytes(FilePath, [.. Encoding.UTF8.GetBytes(Header), 0xC0, 0xC1, (byte)'\n']);

        Assert.Equal("DecoderFallbackException", FeatureDb.Load(FilePath).Problem);
    }
}

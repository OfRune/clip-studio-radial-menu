using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using PaletteNudge.Strings;

namespace PaletteNudge.Tests.Strings;

public sealed partial class StringTableTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("paletteNudge-strings-").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void 문구_파일의_문구가_내장_문구보다_먼저_보인다()
    {
        var table = StringTable.FromText("key,ko\nslot.clear,비우기\n");

        Assert.Equal("비우기", table.Get("slot.clear"));
        Assert.Equal("기능 고르기", table.Get("slot.feature"));
    }

    [Fact]
    public void 문구_파일에_없거나_비어_있는_항목은_내장_한국어로_보이고_키는_보이지_않는다()
    {
        var table = StringTable.FromText("key,ko\nslot.clear,\n");

        Assert.Equal("지우기", table.Get("slot.clear"));
        Assert.Equal("", table.Get("no.such.key"));
    }

    [Fact]
    public void 자리를_채우고_파일에서_자리를_잘못_적었으면_내장_문구로_채운다()
    {
        Assert.Equal("슬롯 3", StringTable.BuiltIn.Format("slot.title", 3));
        Assert.Equal("Slot 3", StringTable.FromText("key,ko\nslot.title,Slot {0}\n").Format("slot.title", 3));
        Assert.Equal("슬롯 3", StringTable.FromText("key,ko\nslot.title,Slot {1}\n").Format("slot.title", 3));
    }

    [Fact]
    public void 따옴표_안의_쉼표_줄바꿈_따옴표와_열_순서를_읽는다()
    {
        var table = StringTable.FromText("en,ko,key\r\nx,\"가, \"\"나\"\"\r\n다\",slot.clear\r\n");

        Assert.Equal("가, \"나\"\r\n다", table.Get("slot.clear"));
    }

    [Fact]
    public void 파일이_없으면_알리지_않고_내장_문구로_시작한다()
    {
        var table = StringTable.Load(Path.Combine(_root, "strings.csv"));

        Assert.Equal("", table.Problem);
        Assert.Equal("지우기", table.Get("slot.clear"));
    }

    [Theory]
    [InlineData("이름,문구\nslot.clear,비우기\n")]
    [InlineData("key,ko\nslot.clear,\"닫히지 않음\n")]
    [InlineData("")]
    [InlineData("key,ko\nslot.clear,\"비우기\"x\n")]
    [InlineData("key,ko\nslot.clear,비\"우기\"\n")]
    public void 읽을_수_없는_파일이면_이유를_남기고_내장_문구로_시작한다(string content)
    {
        var path = Path.Combine(_root, "strings.csv");
        File.WriteAllText(path, content, Encoding.UTF8);

        var table = StringTable.Load(path);

        Assert.NotEqual("", table.Problem);
        Assert.Equal("지우기", table.Get("slot.clear"));
    }

    [Fact]
    public void BOM이_있든_없든_UTF8_파일을_읽는다()
    {
        var path = Path.Combine(_root, "strings.csv");
        foreach (var bom in new[] { true, false })
        {
            File.WriteAllText(path, "key,ko\nslot.clear,비우기\n", new UTF8Encoding(bom));

            var table = StringTable.Load(path);

            Assert.Equal("", table.Problem);
            Assert.Equal("비우기", table.Get("slot.clear"));
        }
    }

    [Fact]
    public void UTF8이_아닌_파일은_깨진_글자를_보이지_않고_내장_문구로_시작한다()
    {
        var path = Path.Combine(_root, "strings.csv");
        // 엑셀에서 "CSV(쉼표로 분리)"로 저장하면 한국어 Windows에서는 CP949가 된다. "비우기"의 CP949 바이트
        File.WriteAllBytes(path, [.. "key,ko\nslot.clear,"u8, 0xBA, 0xF1, 0xBF, 0xEC, 0xB1, 0xE2, (byte)'\n']);

        var table = StringTable.Load(path);

        Assert.NotEqual("", table.Problem);
        Assert.Equal("지우기", table.Get("slot.clear"));
    }

    [Fact]
    public void 문구_파일은_엑셀에서_바로_열리도록_BOM이_있다()
    {
        var bytes = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, StringTable.FileName));

        Assert.Equal([0xEF, 0xBB, 0xBF], bytes[..3]);
    }

    [Fact]
    public void 실행_파일_옆의_문구_파일은_내장_문구와_같다()
    {
        var table = StringTable.Load(Path.Combine(AppContext.BaseDirectory, StringTable.FileName));

        Assert.Equal("", table.Problem);
        Assert.All(StringTable.BuiltIn.Keys, key => Assert.Equal(StringTable.BuiltIn.Get(key), table.Get(key)));
    }

    [Fact]
    public void 코드가_쓰는_항목은_모두_내장_문구에_있고_쓰지_않는_항목은_없다()
    {
        var source = FindSourceFolder();
        var used = Directory.EnumerateFiles(source, "*.*", SearchOption.AllDirectories)
            .Where(path => path.EndsWith(".cs") || path.EndsWith(".xaml"))
            .Where(path => !path.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")
                && !path.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"))
            .SelectMany(path => UsedKey().Matches(File.ReadAllText(path)))
            .Select(match => match.Groups["code"].Success ? match.Groups["code"].Value : match.Groups["xaml"].Value)
            .ToHashSet();
        var builtIn = StringTable.BuiltIn.Keys.ToHashSet();

        Assert.Empty(used.Except(builtIn));
        Assert.Empty(builtIn.Except(used));
    }

    [Fact]
    public void 화면_문구는_코드에_직접_쓰지_않는다()
    {
        // 코드에 남는 한국어: 로그에만 쓰는 이유(사용자 결정 2026-12-19), 사용자에게 보이지 않는 예외 문구,
        // 설정 파일의 키 조합 글자로 쓰는 키 이름(한/영, 한자, 전에 저장한 이름)
        var allowed = AllowedKorean();
        var source = FindSourceFolder();
        var found = Directory.EnumerateFiles(source, "*.*", SearchOption.AllDirectories)
            .Where(path => (path.EndsWith(".cs") || path.EndsWith(".xaml"))
                && !path.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")
                && !path.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"))
            .SelectMany(path => File.ReadLines(path).Select(line => (File: Path.GetRelativePath(source, path), Line: line.Trim())))
            .Where(item => !item.Line.StartsWith("//") && !item.Line.StartsWith("<!--"))
            .Where(item => KoreanLiteral().IsMatch(item.Line) && !allowed.IsMatch(item.Line))
            .Select(item => $"{item.File}: {item.Line}");

        Assert.Empty(found);
    }

    private static string FindSourceFolder()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            var source = Path.Combine(folder.FullName, "src", "PaletteNudge");
            if (Directory.Exists(source))
            {
                return source;
            }
        }

        throw new DirectoryNotFoundException("src/PaletteNudge를 찾지 못했습니다");
    }

    [GeneratedRegex("\"[^\"]*[\uAC00-\uD7A3][^\"]*\"")]
    private static partial Regex KoreanLiteral();

    [GeneratedRegex("""throw new |LogSkip\(|_log\.Write\("skip"|var reason = result == SendResult|^\["(왼쪽|위|오른쪽|아래|키패드 .)"\] = |"키패드 "|=> "(한/영|한자)",$""")]
    private static partial Regex AllowedKorean();

    [GeneratedRegex("""Ui\.(?:Get|Format)\("(?<code>[^"]+)"|\{s:Ui (?<xaml>[^}]+)\}""")]
    private static partial Regex UsedKey();
}

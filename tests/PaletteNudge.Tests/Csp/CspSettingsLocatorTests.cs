using System.IO;
using Microsoft.Data.Sqlite;
using PaletteNudge.Csp;

namespace PaletteNudge.Tests.Csp;

public sealed class CspSettingsLocatorTests : IDisposable
{
    private const string FullNodeTable =
        "CREATE TABLE Node(NodeUuid BLOB, NodeNextUuid BLOB, NodeFirstChildUuid BLOB, NodeShortCutKey INTEGER, NodeName TEXT, NodeHidden INTEGER); CREATE TABLE Manager(RootUuid BLOB)";

    private readonly string _root = Directory.CreateTempSubdirectory("paletteNudge-test-").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void 폴더_이름과_관계없이_도구_파일이_있는_폴더를_최근_수정_순서로_찾는다()
    {
        var old = CreateSettings(@"app\CLIPStudioPaintVer1_5_0", FullNodeTable, new DateTime(2024, 1, 1));
        var recent = CreateSettings(@"app\새 이름", FullNodeTable, new DateTime(2025, 1, 1));
        Directory.CreateDirectory(Path.Combine(_root, @"app\CLIPStudioCommon"));

        Assert.Equal([recent, old], Find("app"));
    }

    [Fact]
    public void 앞의_위치에_없을_때만_구버전_위치를_본다()
    {
        var documents = CreateSettings(@"documents\Old", FullNodeTable);
        Assert.Equal([documents], Find("app", "documents"));

        var app = CreateSettings(@"app\New", FullNodeTable);
        Assert.Equal([app], Find("app", "documents"));
    }

    [Fact]
    public void 직접_지정한_폴더를_맨_앞에_두고_찾은_폴더로도_바꿀_수_있게_남긴다()
    {
        var found = CreateSettings(@"app\A", FullNodeTable);
        var manual = CreateSettings(@"다른 곳\B", FullNodeTable);
        var locator = new CspSettingsLocator([Path.Combine(_root, "app")]);

        Assert.Equal([manual, found], locator.FindFolders(manual).Select(folder => folder.FolderPath));
        Assert.Single(locator.FindFolders(found.ToUpperInvariant()));
        Assert.Equal([found], locator.FindFolders(_root).Select(folder => folder.FolderPath));
    }

    [Fact]
    public void 설정_폴더_안에_둔_백업은_후보로_보지_않는다()
    {
        var settings = CreateSettings(@"app\A", FullNodeTable);
        CreateSettings(@"app\A\백업", FullNodeTable);

        Assert.Equal([settings], Find("app"));
    }

    [Fact]
    public void 아무_데도_없으면_빈_목록이다()
    {
        Assert.Empty(Find("없음"));
    }

    [Theory]
    [InlineData(FullNodeTable, (int)ToolFileState.Supported)]
    [InlineData("CREATE TABLE Node(NodeUuid BLOB, NodeName TEXT)", (int)ToolFileState.Unsupported)]
    [InlineData("CREATE TABLE Node(NodeUuid BLOB, NodeNextUuid BLOB, NodeFirstChildUuid BLOB, NodeShortCutKey INTEGER, NodeName TEXT, NodeHidden INTEGER)", (int)ToolFileState.Unsupported)]
    [InlineData("CREATE TABLE Other(Id INTEGER)", (int)ToolFileState.Unsupported)]
    public void 필요한_표와_열이_있는지_확인한다(string schema, int expected)
    {
        var folder = CreateSettings(@"app\A", schema);

        Assert.Equal((ToolFileState)expected, ToolFileInspector.Inspect(ToolFile(folder)));
    }

    [Fact]
    public void 데이터베이스가_아니면_지원하지_않는_구조다()
    {
        var path = Path.Combine(_root, "text.todb");
        File.WriteAllText(path, new string('x', 2000));

        Assert.Equal(ToolFileState.Unsupported, ToolFileInspector.Inspect(path));
    }

    [Fact]
    public void 다른_프로그램이_쓰는_중이라_잠겨_있으면_복사해서_확인한다()
    {
        var path = ToolFile(CreateSettings(@"app\A", FullNodeTable));
        using var writer = Open(path);
        Execute(writer, "BEGIN EXCLUSIVE");

        Assert.Equal(ToolFileState.Supported, ToolFileInspector.Inspect(path));
    }

    [Fact]
    public void 전혀_열_수_없으면_읽지_못한_상태다()
    {
        var path = ToolFile(CreateSettings(@"app\A", FullNodeTable));
        using var locked = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None);

        Assert.Equal(ToolFileState.Unreadable, ToolFileInspector.Inspect(path));
    }

    [Theory]
    [InlineData("사라진 파일.todb")]
    [InlineData("잘못된\0이름.todb")]
    public void 파일이_없거나_경로가_잘못돼도_멈추지_않고_읽지_못한_상태로_본다(string name)
    {
        Assert.Equal(ToolFileState.Unreadable, ToolFileInspector.Inspect(Path.Combine(_root, name)));
    }

    [Fact]
    public void 확인해도_파일이_바뀌지_않고_열린_채로_남지_않는다()
    {
        var path = ToolFile(CreateSettings(@"app\A", FullNodeTable));
        var before = File.ReadAllBytes(path);
        var modified = File.GetLastWriteTimeUtc(path);

        ToolFileInspector.Inspect(path);

        Assert.Equal(modified, File.GetLastWriteTimeUtc(path));
        using var exclusive = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None);
        var after = new byte[exclusive.Length];
        exclusive.ReadExactly(after);
        Assert.Equal(before, after);
        Assert.Single(Directory.GetFiles(Path.GetDirectoryName(path)!));
    }

    private IEnumerable<string> Find(params string[] roots) =>
        new CspSettingsLocator([.. roots.Select(root => Path.Combine(_root, root))])
            .FindFolders()
            .Select(folder => folder.FolderPath);

    private string CreateSettings(string folder, string schema, DateTime? modified = null)
    {
        var path = Path.Combine(_root, folder);
        Directory.CreateDirectory(Path.Combine(path, "Tool"));
        using (var connection = Open(ToolFile(path)))
        {
            Execute(connection, schema);
        }

        if (modified is { } time)
        {
            File.SetLastWriteTimeUtc(ToolFile(path), time);
        }

        return path;
    }

    private static string ToolFile(string folder) => Path.Combine(folder, "Tool", "EditImageTool.todb");

    private static SqliteConnection Open(string path)
    {
        var connection = new SqliteConnection($"Data Source={path};Pooling=False");
        connection.Open();
        return connection;
    }

    private static void Execute(SqliteConnection connection, string sql)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }
}

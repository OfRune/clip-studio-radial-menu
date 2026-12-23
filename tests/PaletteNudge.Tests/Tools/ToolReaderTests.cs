using System.IO;
using Microsoft.Data.Sqlite;
using PaletteNudge.Tools;

namespace PaletteNudge.Tests.Tools;

public sealed class ToolReaderTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("paletteNudge-test-").FullName;

    private string FilePath => Path.Combine(_root, "EditImageTool.todb");

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void 도구와_그룹과_서브툴을_연결_순서대로_읽고_숨긴_서브툴은_뺀다()
    {
        FakeToolFile.CreatePens(FilePath);
        FakeToolFile.Execute(FilePath, "UPDATE Node SET NodeShortCutKey = 30 WHERE NodeName = '숨김'");

        var result = ToolReader.Read(FilePath);

        Assert.False(result.HasBrokenLinks);
        // 숨긴 서브툴의 키도 이미 쓰는 키다
        Assert.Equal([30, 49], result.UsedKeys.Order());
        Assert.Equal(new Dictionary<int, string> { [30] = "숨김", [49] = "둥근 펜" }, result.KeyOwners);
        // 숨긴 서브툴의 이름도 같은 키를 함께 쓰는 항목으로 알린다
        Assert.Equal([("둥근 펜", 49), ("숨김", 30)], result.KeyUsers.Select(user => (user.Name, user.Key)));
        var tool = Assert.Single(result.Tools);
        Assert.Equal("펜", tool.Name);
        Assert.Equal(["펜", "마커"], tool.Groups.Select(group => group.Name));
        Assert.Equal(
            [new SubTool($"{7:X32}", "G펜", 0), new SubTool($"{5:X32}", "둥근 펜", 49)],
            tool.Groups[0].SubTools);
        Assert.Equal(["사인펜"], tool.Groups[1].SubTools.Select(subTool => subTool.Name));
    }

    [Fact]
    public void 도구와_그룹에_지정된_단축키도_읽는다()
    {
        FakeToolFile.CreatePens(FilePath);
        FakeToolFile.Execute(FilePath, $"UPDATE Node SET NodeShortCutKey = 16 WHERE NodeUuid = {FakeToolFile.Uuid(2)}");
        FakeToolFile.Execute(FilePath, $"UPDATE Node SET NodeShortCutKey = 11 WHERE NodeUuid = {FakeToolFile.Uuid(4)}");

        var result = ToolReader.Read(FilePath);

        var tool = Assert.Single(result.Tools);
        Assert.Equal((16, 0, 11), (tool.ShortcutKey, tool.Groups[0].ShortcutKey, tool.Groups[1].ShortcutKey));
        Assert.Equal([11, 16, 49], result.UsedKeys.Order());
    }

    [Theory]
    [InlineData(7)] // 처음으로 되돌아가는 순환
    [InlineData(99)] // 없는 항목
    [InlineData(4)] // 다른 자리에 있는 항목
    public void 연결이_끊기거나_순환하면_읽은_데까지만_쓰고_알린다(byte next)
    {
        FakeToolFile.CreatePens(FilePath);
        FakeToolFile.Execute(FilePath, $"UPDATE Node SET NodeNextUuid = {FakeToolFile.Uuid(next)} WHERE NodeName = '둥근 펜'");

        var result = ToolReader.Read(FilePath);

        Assert.True(result.HasBrokenLinks);
        Assert.Equal(["G펜", "둥근 펜"], result.Tools[0].Groups[0].SubTools.Select(subTool => subTool.Name).Take(2));
    }

    [Fact]
    public void 두_그룹이_같은_서브툴을_가리켜도_한_번만_읽는다()
    {
        FakeToolFile.CreatePens(FilePath);
        FakeToolFile.Execute(FilePath, $"UPDATE Node SET NodeNextUuid = {FakeToolFile.Uuid(7)} WHERE NodeName = '사인펜'");

        var result = ToolReader.Read(FilePath);

        Assert.Equal([["G펜", "둥근 펜"], ["사인펜"]], result.Tools[0].Groups.Select(group => group.SubTools.Select(subTool => subTool.Name).ToArray()));
        Assert.True(result.HasBrokenLinks);
    }

    [Fact]
    public void 시작_항목이_없으면_읽지_못한_것으로_본다()
    {
        FakeToolFile.Create(FilePath);

        Assert.Throws<InvalidDataException>(() => ToolReader.Read(FilePath));
    }

    [Fact]
    public void 다른_프로그램이_쓰는_중이면_복사해서_읽는다()
    {
        FakeToolFile.CreatePens(FilePath);
        using var writer = new SqliteConnection($"Data Source={FilePath};Pooling=False");
        writer.Open();
        using var command = writer.CreateCommand();
        command.CommandText = "BEGIN EXCLUSIVE";
        command.ExecuteNonQuery();

        Assert.Single(ToolReader.Read(FilePath).Tools);
    }
}

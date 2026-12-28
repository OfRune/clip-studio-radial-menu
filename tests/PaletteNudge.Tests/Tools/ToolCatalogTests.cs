using System.IO;
using PaletteNudge.Csp;
using PaletteNudge.Logging;
using PaletteNudge.Tools;

namespace PaletteNudge.Tests.Tools;

public sealed class ToolCatalogTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("paletteNudge-test-").FullName;
    private readonly LogService _log;
    private readonly ToolCatalog _catalog;
    private readonly ToolListViewModel _view;

    public ToolCatalogTests()
    {
        _log = new LogService(Path.Combine(_root, "logs"));
        _catalog = new ToolCatalog(_log);
        _view = new ToolListViewModel(_catalog);
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        Directory.CreateDirectory(Path.GetDirectoryName(MenuPath)!);
        FakeToolFile.CreatePens(FilePath);
        FakeToolFile.CreateMenu(MenuPath, ("0", 0), ("F13", 4));
        FakeToolFile.AddStepCommands(MenuPath);
    }

    private string Folder => Path.Combine(_root, "settings");

    private string FilePath => CspSettingsFolder.ToolFilePathIn(Folder);

    private string MenuPath => CspSettingsFolder.MenuShortcutPathIn(Folder);

    public void Dispose()
    {
        Assert.True(_log.Close(TimeSpan.FromSeconds(30)));
        Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public async Task 파일을_정하면_읽고_시각과_결과를_남긴다()
    {
        Assert.Equal("아직 읽지 않았습니다", _view.LastReadText);

        await _catalog.UseFolderAsync(Folder);

        Assert.Single(_view.Tools);
        Assert.Equal("", _view.ErrorText);
        Assert.StartsWith("마지막으로 읽은 시각", _view.LastReadText);
        Assert.True(_view.CanReload);
        Assert.Equal(new Dictionary<string, string> { ["0"] = "command", [","] = "subtoolprevioussubtool", ["."] = "subtoolnextsubtool" }, _catalog.MenuCommands);
        Assert.Contains("\"ok\":true,\"groups\":2,\"subTools\":3", Assert.Single(ReadLog()));
    }

    [Fact]
    public async Task 앱이_받는_키가_도구의_단축키와_겹칠_때만_목록을_다시_만든다()
    {
        FakeToolFile.Execute(FilePath, "UPDATE Node SET NodeShortCutKey = 28 WHERE NodeName = '둥근 펜'");
        await _catalog.UseFolderAsync(Folder);
        var shown = _view.Tools;
        Assert.Contains("키 1", shown[0].Children[0].Detail);
        var changed = 0;
        _catalog.Changed += (_, _) => changed++;

        _catalog.UseAppKeys(new HashSet<int> { 0x70 });
        Assert.Equal(0, changed);
        Assert.Same(shown, _view.Tools);

        _catalog.UseAppKeys(new HashSet<int> { 0x70, '1' });
        Assert.Equal(1, changed);
        Assert.Contains("바로 실행 키", _view.Tools[0].Children[0].Detail);

        _catalog.UseAppKeys(new HashSet<int>());
        Assert.Contains("키 1", _view.Tools[0].Children[0].Detail);
    }

    [Fact]
    public async Task 수정_시각이_바뀌었을_때만_다시_읽는다()
    {
        await _catalog.UseFolderAsync(Folder);
        var first = _catalog.Tools;
        var shown = _view.Tools;

        await _catalog.ReloadIfChangedAsync();
        Assert.Same(first, _catalog.Tools);
        Assert.Same(shown, _view.Tools);

        RenameTool("새 펜");
        await _catalog.ReloadIfChangedAsync();
        Assert.Equal("새 펜", _catalog.Tools[0].Name);
        Assert.Equal("새 펜", _view.Tools[0].Name);
    }

    [Fact]
    public async Task 이름으로_찾으면_맞는_서브툴만_보이고_비우면_모두_보인다()
    {
        await _catalog.UseFolderAsync(Folder);
        var all = _view.Tools;
        var target = all[0].Children[^1].Children[^1];

        _view.SearchText = $" {target.Name} ";
        var tool = Assert.Single(_view.Tools);
        Assert.Contains(target, tool.Children.SelectMany(group => group.Children));
        Assert.All(tool.Children.SelectMany(group => group.Children), item => Assert.Contains(target.Name, item.Name));

        _view.SearchText = "없는 이름";
        Assert.Empty(_view.Tools);

        _view.SearchText = "";
        Assert.Same(all, _view.Tools);
    }

    [Fact]
    public async Task 처음_읽기에_실패했으면_처음_성공한_때를_기준으로_새_서브툴을_찾고_다시_실패해도_남긴다()
    {
        var saved = File.ReadAllBytes(FilePath);
        File.WriteAllText(FilePath, "깨진 파일");
        await _catalog.UseFolderAsync(Folder);
        Assert.True(_catalog.HasFailed);

        File.WriteAllBytes(FilePath, saved);
        await _catalog.ReloadAsync();
        Assert.Empty(_catalog.NewSubTools);

        FakeToolFile.AddNode(FilePath, 20, "새 붓");
        FakeToolFile.Execute(FilePath, $"UPDATE Node SET NodeNextUuid = {FakeToolFile.Uuid(20)} WHERE NodeName = '사인펜'");
        await _catalog.ReloadAsync();
        Assert.Equal("새 붓", Assert.Single(_view.NewSubTools).Name);

        File.WriteAllText(FilePath, "깨진 파일");
        await _catalog.ReloadAsync();
        Assert.Single(_catalog.NewSubTools);
        await _catalog.UseFolderAsync(null);
        Assert.Empty(_catalog.NewSubTools);
    }

    [Fact]
    public async Task 사용자가_요청하면_바뀌지_않았어도_다시_읽는다()
    {
        await _catalog.UseFolderAsync(Folder);
        var first = _catalog.Tools;

        await _catalog.ReloadAsync();

        Assert.NotSame(first, _catalog.Tools);
    }

    [Fact]
    public async Task 읽지_못하면_알리고_앞의_목록을_남기며_읽을_수_있게_되면_되살린다()
    {
        await _catalog.UseFolderAsync(Folder);
        var moved = FilePath + ".moved";
        File.Move(FilePath, moved);

        await _catalog.ReloadIfChangedAsync();
        await _catalog.ReloadIfChangedAsync();
        Assert.Contains("앞서 읽은 목록", _view.ErrorText);
        Assert.Single(_view.Tools);

        File.Move(moved, FilePath);
        await _catalog.ReloadIfChangedAsync();
        Assert.Equal("", _view.ErrorText);

        // 되풀이한 실패는 한 번만 남긴다
        Assert.Single(ReadLog(), line => line.Contains("\"kind\":\"error\""));
    }

    [Fact]
    public async Task 쓸_수_있는_파일이_없으면_알리고_목록을_비운다()
    {
        await _catalog.UseFolderAsync(Folder);

        await _catalog.UseFolderAsync(null);

        Assert.Equal("CSP의 도구 정보를 읽지 못했습니다", _view.ErrorText);
        Assert.Empty(_view.Tools);
        Assert.True(_view.CanReload);
    }

    [Fact]
    public async Task 읽는_동안_파일이_바뀌면_나중에_정한_파일의_결과만_쓴다()
    {
        var other = Path.Combine(_root, "other");
        Directory.CreateDirectory(Path.Combine(other, "Tool"));
        File.Copy(FilePath, CspSettingsFolder.ToolFilePathIn(other));
        RenameTool("앞의 펜");

        await Task.WhenAll(_catalog.UseFolderAsync(Folder), _catalog.UseFolderAsync(other));

        Assert.Equal("펜", _catalog.Tools[0].Name);
        Assert.Single(ReadLog(), line => line.Contains("\"kind\":\"read\""));
    }

    [Fact]
    public async Task 메뉴_단축키가_기준_키와_겹치게_바뀌면_다시_읽고_키_순서를_막는다()
    {
        await _catalog.UseFolderAsync(Folder);
        // 수정키가 붙은 단축키는 겹치지 않는다
        Assert.Equal("F13", _view.Tools[0].Children[0].Children[1].Detail);

        FakeToolFile.Execute(MenuPath, "UPDATE shortcutmenu SET modifier = 0");
        File.SetLastWriteTimeUtc(MenuPath, File.GetLastWriteTimeUtc(MenuPath).AddSeconds(1));
        await _catalog.ReloadIfChangedAsync();

        Assert.All(_view.Tools[0].Children[0].Children, subTool => Assert.Null(subTool.Keys));
        Assert.Contains("메뉴 명령", _view.Tools[0].Children[0].Detail);
    }

    [Fact]
    public async Task CSP에서_이전과_다음_보조_도구의_단축키를_바꾸면_새_키로_키_순서를_다시_만든다()
    {
        await _catalog.UseFolderAsync(Folder);
        Assert.Contains(_view.Tools[0].Children[0].Children, subTool => subTool.Detail is "F13 ." or "F13 ,");

        FakeToolFile.Execute(MenuPath, "UPDATE shortcutmenu SET shortcut = 'F5' WHERE menucommand LIKE 'subtool%subtool'");
        File.SetLastWriteTimeUtc(MenuPath, File.GetLastWriteTimeUtc(MenuPath).AddSeconds(1));
        await _catalog.ReloadIfChangedAsync();

        Assert.Equal(("F5", "F5"), (_catalog.StepKeys.Previous?.Text, _catalog.StepKeys.Next?.Text));
        Assert.Contains(_view.Tools[0].Children[0].Children, subTool => subTool.Detail == "F13 F5");

        // 앱이 그 키를 받으면 보내지 않고 이유를 보인다
        _catalog.UseAppKeys(new HashSet<int> { 0x74 });
        Assert.Contains(_view.Tools[0].Children[0].Children, subTool => subTool.Detail.Contains("바로 실행 키와 같습니다"));
    }

    [Theory]
    [InlineData("ALTER TABLE shortcutmenu DROP COLUMN shortcut")]
    [InlineData("DELETE FROM shortcutmenu")]
    public async Task 메뉴_단축키를_알_수_없으면_목록은_보이고_확인하지_못했다고_알린다(string sql)
    {
        FakeToolFile.Execute(MenuPath, sql);

        await _catalog.UseFolderAsync(Folder);

        Assert.Equal("F13", _view.Tools[0].Children[0].Children[1].Detail);
        Assert.Contains("메뉴 단축키를 읽지 못해", _view.ErrorText);
        Assert.Contains(ReadLog(), line => line.Contains("MenuShortcutReader"));
    }

    private void RenameTool(string name)
    {
        FakeToolFile.Execute(FilePath, $"UPDATE Node SET NodeName = '{name}' WHERE NodeUuid = {FakeToolFile.Uuid(2)}");
        // 같은 시각 단위 안에 저장되어도 바뀐 것으로 보이게 한다
        File.SetLastWriteTimeUtc(FilePath, File.GetLastWriteTimeUtc(FilePath).AddSeconds(1));
    }

    private string[] ReadLog()
    {
        Assert.True(_log.Close(TimeSpan.FromSeconds(30)));
        return File.ReadAllLines(Assert.Single(Directory.GetFiles(_log.Folder)));
    }
}

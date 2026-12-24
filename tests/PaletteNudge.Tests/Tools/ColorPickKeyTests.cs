using System.IO;
using PaletteNudge.Csp;
using PaletteNudge.Features;
using PaletteNudge.Logging;
using PaletteNudge.Setup;
using PaletteNudge.Tools;

namespace PaletteNudge.Tests.Tools;

/// <summary>화면색 추출 단축키를 읽고, 지정하고, 되돌린다(ui-ux FR-046, settings-storage FR-015). 모두 임시 폴더의 시험용 파일로 시험한다.</summary>
public sealed class ColorPickKeyTests : IDisposable
{
    private const string Command = ColorPickKey.Command;
    private const string SideTrigger =
        "CREATE TRIGGER side AFTER UPDATE OF shortcut ON shortcutmenu BEGIN UPDATE shortcutmenu SET shortcut = 'F2' WHERE menucommand = 'command'; END";

    private static readonly CspInstall Verified = new("CLIPStudioPaint.exe", new Version(1, 13, 2));

    private readonly string _root = Directory.CreateTempSubdirectory("paletteNudge-test-").FullName;
    private readonly LogService _log;
    private readonly OriginalKeys _original;

    public ColorPickKeyTests()
    {
        _log = new LogService(Path.Combine(_root, "logs"));
        _original = new OriginalKeys(Backups, _log);
        Directory.CreateDirectory(Path.GetDirectoryName(ToolFile)!);
        Directory.CreateDirectory(Path.GetDirectoryName(MenuFile)!);
        FakeToolFile.CreatePens(ToolFile);
        // 펜 그룹에 기준 키가 없어야 새로 지정한다
        FakeToolFile.Execute(ToolFile, "UPDATE Node SET NodeShortCutKey = 0 WHERE NodeName = '둥근 펜'");
        FakeToolFile.CreateMenu(MenuFile, ("F1", 0));
    }

    private string Settings => Path.Combine(_root, "settings");

    private string ToolFile => CspSettingsFolder.ToolFilePathIn(Settings);

    private string MenuFile => CspSettingsFolder.MenuShortcutPathIn(Settings);

    private string Backups => Path.Combine(_root, "backups");

    public void Dispose()
    {
        Assert.True(_log.Close(TimeSpan.FromSeconds(30)));
        Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public void 단축키가_없으면_F24부터_빈_키를_고른다()
    {
        FakeToolFile.AddMenuCommand(MenuFile, Command);
        // 수정키가 다르면 다른 단축키다
        FakeToolFile.AddMenuCommand(MenuFile, "plain", "F24");
        Assert.Equal((ColorPickKeyState.Assignable, "Ctrl+Alt+Shift+F24", false), Read());

        FakeToolFile.AddMenuCommand(MenuFile, "other", "f24", 7);
        Assert.Equal((ColorPickKeyState.Assignable, "Ctrl+Alt+Shift+F23", true), Read());

        for (var number = 13; number < 24; number++)
        {
            FakeToolFile.AddMenuCommand(MenuFile, $"other{number}", $"F{number}", 7);
        }

        Assert.Equal((ColorPickKeyState.NoFreeKey, null, false), Read());
    }

    [Fact]
    public void 이미_있는_단축키는_그대로_돌려준다()
    {
        FakeToolFile.AddMenuCommand(MenuFile, Command, "K", 3);

        Assert.Equal((ColorPickKeyState.Assigned, "Alt+Shift+K", false), Read());
    }

    [Fact]
    public void 표나_행이_없거나_읽지_못하면_지정하지_않는다()
    {
        Assert.Equal(ColorPickKeyState.NoRow, ColorPickKey.Read(MenuFile).State);

        FakeToolFile.Execute(MenuFile, "DELETE FROM shortcutmenu");
        Assert.Equal(ColorPickKeyState.Unreadable, ColorPickKey.Read(MenuFile).State);

        File.Delete(MenuFile);
        Assert.Equal(ColorPickKeyState.Unreadable, ColorPickKey.Read(MenuFile).State);

        FakeToolFile.CreateCleanMenu(MenuFile);
        Assert.Equal(ColorPickKeyState.NoTable, ColorPickKey.Read(MenuFile).State);
    }

    [Fact]
    public void 기준_키와_함께_두_칸만_고치고_앱이_그_키를_보낸다()
    {
        FakeToolFile.AddMenuCommand(MenuFile, Command);
        var (menu, before) = (File.ReadAllBytes(MenuFile), ToolFileSnapshot.Read(MenuFile));

        var result = Apply(Plan());

        Assert.Equal((ToolWriteStatus.Applied, ""), (result.Status, result.Reason));
        Assert.Equal(49, ToolReader.Read(ToolFile).Tools[0].Groups[0].SubTools[0].ShortcutKey);
        var differences = ToolFileSnapshot.Read(MenuFile).DifferencesFrom(before);
        Assert.Equal(["modifier", "shortcut"], differences.Keys.Select(cell => cell.Column).Order());
        Assert.Equal(menu, File.ReadAllBytes(Path.Combine(result.BackupFolder!, "Shortcut", "default.khc")));

        var item = FeatureDb.Load(Path.Combine(AppContext.BaseDirectory, FeatureDb.FileName)).Find("F0076")!;
        Assert.Equal(Command, item.Command);
        Assert.Equal("Ctrl+Shift+Alt+F24", new FeatureKeys(MenuShortcutReader.ReadAll(MenuFile), _ => null).Resolve(item).Keys!.Text);
        Assert.Equal(ToolWriteStatus.NothingToChange, Apply(Plan()).Status);
    }

    [Fact]
    public void 이_단축키만_지정할_때는_도구_파일을_건드리지_않는다()
    {
        FakeToolFile.AddMenuCommand(MenuFile, Command);
        var tool = File.ReadAllBytes(ToolFile);

        Assert.Equal(ToolWriteStatus.Applied, Apply(ColorOnly()).Status);

        Assert.Equal(tool, File.ReadAllBytes(ToolFile));
        Assert.Equal(ColorPickKeyState.Assigned, ColorPickKey.Read(MenuFile).State);
    }

    [Theory]
    [InlineData(SideTrigger)] // 의도하지 않은 행이 바뀜
    [InlineData("CREATE TRIGGER stop BEFORE UPDATE ON shortcutmenu BEGIN SELECT RAISE(ABORT, '막음'); END")] // 쓰는 중 오류
    public void 단축키_파일에_실패하면_도구_파일도_고치기_전으로_돌아간다(string trigger)
    {
        FakeToolFile.AddMenuCommand(MenuFile, Command);
        FakeToolFile.Execute(MenuFile, trigger);

        AssertBothUnchanged(ToolWriteStatus.Failed, Plan());
    }

    [Fact]
    public void 도구_파일에_실패하면_단축키_파일도_고치기_전으로_돌아간다()
    {
        FakeToolFile.AddMenuCommand(MenuFile, Command);
        FakeToolFile.Execute(
            ToolFile,
            "CREATE TRIGGER side AFTER UPDATE OF NodeShortCutKey ON Node BEGIN UPDATE Node SET NodeHidden = 1 WHERE NodeName = '마커'; END");

        AssertBothUnchanged(ToolWriteStatus.Failed, Plan());
    }

    [Fact]
    public void CSP가_실행_중이거나_확인한_뒤_달라졌으면_둘_다_건드리지_않는다()
    {
        FakeToolFile.AddMenuCommand(MenuFile, Command);
        var plan = Plan();
        AssertBothUnchanged(ToolWriteStatus.Refused, plan, isCspRunning: true);

        File.WriteAllText(MenuFile + "-journal", "");
        AssertBothUnchanged(ToolWriteStatus.Refused, plan);
        File.Delete(MenuFile + "-journal");

        FakeToolFile.AddMenuCommand(MenuFile, "other", "F24", 7);
        AssertBothUnchanged(ToolWriteStatus.PlanChanged, plan);
    }

    [Fact]
    public void 표가_없으면_기준_키만_지정하고_기다리는_사이_생기면_다시_확인받는다()
    {
        File.Delete(MenuFile);
        FakeToolFile.CreateCleanMenu(MenuFile);
        var menu = File.ReadAllBytes(MenuFile);
        var plan = Plan();

        FakeToolFile.CreateMenu(MenuFile, ("F1", 0));
        FakeToolFile.AddMenuCommand(MenuFile, Command);
        AssertBothUnchanged(ToolWriteStatus.PlanChanged, plan);

        File.WriteAllBytes(MenuFile, menu);
        Assert.Equal(ToolWriteStatus.Applied, Apply(plan).Status);
        Assert.Equal(menu, File.ReadAllBytes(MenuFile));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)] // 처음에는 단축키 표가 없었음
    public void 복원하면_앱이_지정한_단축키를_없앤다(bool hadTable)
    {
        if (!hadTable)
        {
            File.Delete(MenuFile);
            FakeToolFile.CreateCleanMenu(MenuFile);
            Assert.True(_original.Keep(Settings));
            FakeToolFile.CreateMenu(MenuFile, ("F1", 0));
        }

        FakeToolFile.AddMenuCommand(MenuFile, Command);
        var before = ToolFileSnapshot.Read(MenuFile);
        Assert.Equal(ToolWriteStatus.Applied, Apply(ColorOnly()).Status);

        var restore = new KeyRestoreViewModel(RestorePlan, () => false, Restore, _log);
        Assert.Equal("", restore.FindNothingToRestore(ToolReader.Read(ToolFile)));
        Assert.True(restore.CanConfirm);
        Assert.Equal(("화면색 추출", "Ctrl+Alt+Shift+F24 → 없음"), (restore.Rows[^1].Title, restore.Rows[^1].Summary));

        Assert.Equal(ToolWriteStatus.Applied, Restore(RestorePlan()).Status);
        Assert.Empty(ToolFileSnapshot.Read(MenuFile).DifferencesFrom(before));
        Assert.False(RestorePlan().HasChanges);
    }

    [Fact]
    public void 사용자가_바꿨거나_처음부터_있던_단축키는_복원하지_않는다()
    {
        FakeToolFile.AddMenuCommand(MenuFile, Command);
        Assert.Equal(ToolWriteStatus.Applied, Apply(ColorOnly()).Status);
        FakeToolFile.Execute(MenuFile, $"UPDATE shortcutmenu SET shortcut = 'K', modifier = 3 WHERE menucommand = '{Command}'");
        Assert.Null(RestorePlan().ColorKey);

        // 처음부터 앱이 고르는 키와 같은 키를 쓰던 사용자
        FakeToolFile.Execute(MenuFile, $"UPDATE shortcutmenu SET shortcut = 'F24', modifier = 7 WHERE menucommand = '{Command}'");
        File.Copy(MenuFile, _original.FindMenuFile(Settings)!, overwrite: true);
        Assert.Null(RestorePlan().ColorKey);
    }

    [Fact]
    public async Task 연결_화면의_목록에_상태를_보이고_그룹_수에는_넣지_않는다()
    {
        FakeToolFile.AddMenuCommand(MenuFile, Command);
        var catalog = new ToolCatalog(_log);
        var status = new BaseKeyStatusViewModel(catalog);
        await catalog.UseFolderAsync(Settings);
        var row = status.Rows[^1];
        Assert.Equal(("화면색 추출", true, false), (row.Group, row.NeedsKey, row.IsReady));
        var summary = status.SummaryText;

        Assert.Equal(ToolWriteStatus.Applied, Apply(ColorOnly()).Status);
        await catalog.ReloadAsync();
        Assert.Equal(("Ctrl+Alt+Shift+F24", true), (status.Rows[^1].Key, status.Rows[^1].IsReady));
        Assert.Equal(summary, status.SummaryText);

        File.Delete(MenuFile);
        FakeToolFile.CreateCleanMenu(MenuFile);
        await catalog.ReloadAsync();
        Assert.Contains("단축키 설정 창", status.Rows[^1].ProblemText);
    }

    private (ColorPickKeyState, string?, bool) Read()
    {
        var key = ColorPickKey.Read(MenuFile);
        return (key.State, key.Shortcut?.DisplayName, key.IsAlternative);
    }

    private BaseKeyPlan Plan()
    {
        var read = ToolReader.Read(ToolFile);
        var groups = read.Tools.SelectMany(tool => tool.Groups).Select(group => group.Uuid).ToList();
        return BaseKeyPlanner.Plan(read, MenuShortcutReader.Read(MenuFile), groups) with { ColorKey = ColorPickKey.Read(MenuFile) };
    }

    private BaseKeyPlan ColorOnly() =>
        BaseKeyPlanner.Plan(ToolReader.Read(ToolFile), MenuShortcutReader.Read(MenuFile), []) with { ColorKey = ColorPickKey.Read(MenuFile) };

    private void AssertBothUnchanged(ToolWriteStatus status, BaseKeyPlan plan, bool isCspRunning = false)
    {
        var (tool, menu) = (File.ReadAllBytes(ToolFile), File.ReadAllBytes(MenuFile));

        Assert.Equal(status, Apply(plan, isCspRunning).Status);

        Assert.Equal(tool, File.ReadAllBytes(ToolFile));
        Assert.Equal(menu, File.ReadAllBytes(MenuFile));
    }

    private ToolWriteResult Apply(BaseKeyPlan plan, bool isCspRunning = false) =>
        new ToolWriter(Backups, () => isCspRunning, _log).Apply(Verified, Settings, plan);

    private KeyRestorePlan RestorePlan() => KeyRestorePlan.Create(_original, Settings);

    private ToolWriteResult Restore(KeyRestorePlan plan) => new ToolWriter(Backups, () => false, _log).Restore(Verified, Settings, plan);
}

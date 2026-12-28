using System.IO;
using PaletteNudge.Csp;
using PaletteNudge.Logging;
using PaletteNudge.Tools;

namespace PaletteNudge.Tests.Tools;

/// <summary>모두 임시 폴더의 시험용 파일로 시험한다. 실제 CSP 폴더는 쓰지 않는다.</summary>
public sealed class ToolWriterTests : IDisposable
{
    private static readonly CspInstall Verified = new("CLIPStudioPaint.exe", new Version(1, 13, 2));

    private readonly string _root = Directory.CreateTempSubdirectory("paletteNudge-test-").FullName;
    private readonly LogService _log;

    public ToolWriterTests()
    {
        _log = new LogService(Path.Combine(_root, "logs"));
        Directory.CreateDirectory(Path.GetDirectoryName(ToolFile)!);
        FakeToolFile.CreatePens(ToolFile);
        // 펜 그룹에는 메뉴 명령과 겹쳐 기준 키로 쓸 수 없는 숫자 1만 있다
        FakeToolFile.Execute(ToolFile, "UPDATE Node SET NodeShortCutKey = 28 WHERE NodeName = '둥근 펜'");
        File.WriteAllText(Path.Combine(Path.GetDirectoryName(ToolFile)!, "default.tgm"), "배치");
        Directory.CreateDirectory(Path.GetDirectoryName(MenuFile)!);
        FakeToolFile.CreateMenu(MenuFile, ("F1", 0), ("1", 0));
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
    public void 백업하고_계획한_단축키만_고친다()
    {
        var original = File.ReadAllBytes(ToolFile);

        var result = Apply(Plan());

        Assert.Equal((ToolWriteStatus.Applied, ""), (result.Status, result.Reason));
        var groups = ToolReader.Read(ToolFile).Tools[0].Groups;
        Assert.Equal([("G펜", 49), ("둥근 펜", 28)], groups[0].SubTools.Select(subTool => (subTool.Name, subTool.ShortcutKey)));
        Assert.Equal([("사인펜", 50)], groups[1].SubTools.Select(subTool => (subTool.Name, subTool.ShortcutKey)));
        Assert.Equal(original, File.ReadAllBytes(Path.Combine(result.BackupFolder!, "EditImageTool.todb")));
        Assert.Equal("배치", File.ReadAllText(Path.Combine(result.BackupFolder!, "default.tgm")));
        Assert.Equal(2, Directory.GetFiles(Path.GetDirectoryName(ToolFile)!).Length);

        var log = ReadLog();
        Assert.Equal(["plan", "original", "backup", "result"], log.Select(line => line.Split("\"step\":\"")[1].Split('"')[0]));
        Assert.Contains("\"subTool\":\"G펜\"", log[0]);
        Assert.Contains("\"status\":\"Applied\"", log[3]);
    }

    [Fact]
    public void 이미_있는_단축키를_기준_키로_쓰는_그룹은_고치지_않는다()
    {
        FakeToolFile.Execute(ToolFile, "UPDATE Node SET NodeShortCutKey = 1 WHERE NodeName = '둥근 펜'");

        Assert.Equal(ToolWriteStatus.Applied, Apply(Plan()).Status);

        var groups = ToolReader.Read(ToolFile).Tools[0].Groups;
        Assert.Equal([("G펜", 0), ("둥근 펜", 1)], groups[0].SubTools.Select(subTool => (subTool.Name, subTool.ShortcutKey)));
        Assert.Equal([("사인펜", 49)], groups[1].SubTools.Select(subTool => (subTool.Name, subTool.ShortcutKey)));
    }

    [Fact]
    public void 다시_하면_고칠_것이_없다()
    {
        Apply(Plan());

        var result = Apply(Plan());

        Assert.Equal(new ToolWriteResult(ToolWriteStatus.NothingToChange), result);
        Assert.Single(Directory.GetDirectories(Backups, "Tool-*"));
    }

    [Fact]
    public void 의도하지_않은_값이_바뀌면_백업으로_되돌린다()
    {
        FakeToolFile.Execute(
            ToolFile,
            "CREATE TRIGGER side AFTER UPDATE OF NodeShortCutKey ON Node BEGIN UPDATE Node SET NodeHidden = 1 WHERE NodeName = '마커'; END");

        AssertUnchanged(ToolWriteStatus.Failed, "되돌렸습니다", Plan());
        Assert.Contains(ReadLog(), line => line.Contains("\"step\":\"restore\",\"ok\":true"));
    }

    [Fact]
    public void 고치는_중에_오류가_나면_하나도_바뀌지_않는다()
    {
        FakeToolFile.Execute(
            ToolFile,
            "CREATE TRIGGER stop BEFORE UPDATE ON Node WHEN OLD.NodeName = '사인펜' BEGIN SELECT RAISE(ABORT, '막음'); END");

        AssertUnchanged(ToolWriteStatus.Failed, "오류가 나서", Plan());
    }

    [Theory]
    [InlineData("UPDATE Node SET NodeShortCutKey = 5 WHERE NodeName = 'G펜'")] // 고칠 서브툴에 키가 생김
    [InlineData("UPDATE Node SET NodeShortCutKey = 49 WHERE NodeName = '숨김'")] // 지정할 키를 다른 서브툴이 씀
    [InlineData("UPDATE Node SET NodeHidden = 1 WHERE NodeName = '사인펜'")] // 고칠 서브툴이 목록에서 없어짐
    [InlineData("UPDATE Node SET NodeName = '새 이름' WHERE NodeName = '둥근 펜'")] // 고치지 않는 서브툴만 바뀜
    public void 계획한_뒤_파일이_바뀌었으면_고치지_않는다(string change)
    {
        var plan = Plan();
        FakeToolFile.Execute(ToolFile, change);

        AssertUnchanged(ToolWriteStatus.PlanChanged, "단축키가 바뀌어", plan);
        Assert.False(Directory.Exists(Backups));
    }

    [Fact]
    public void 계획한_뒤_메뉴가_그_키를_쓰면_고치지_않는다()
    {
        var plan = Plan();
        FakeToolFile.Execute(MenuFile, "UPDATE shortcutmenu SET shortcut = 'F13'");

        AssertUnchanged(ToolWriteStatus.PlanChanged, "단축키가 바뀌어", plan);
    }

    [Fact]
    public void 계획한_뒤_도구_항목의_연결이_끊겼으면_고치지_않는다()
    {
        var plan = Plan();
        FakeToolFile.Execute(ToolFile, "DELETE FROM Node WHERE NodeName = '사인펜'");

        AssertUnchanged(ToolWriteStatus.Refused, "일부를 읽지 못해", plan);
    }

    [Fact]
    public void 메뉴_단축키를_읽지_못하면_고치지_않는다()
    {
        var plan = Plan();
        File.Delete(MenuFile);

        AssertUnchanged(ToolWriteStatus.Refused, "읽지 못해", plan);
    }

    [Theory]
    [InlineData("UPDATE Node SET NodeShortCutKey = 5 WHERE NodeName = '사인펜'")] // 고칠 서브툴
    [InlineData("UPDATE Node SET NodeName = '새 이름' WHERE NodeName = '둥근 펜'")] // 고치지 않는 서브툴
    public void 백업하는_동안_도구_파일이_바뀌면_고치지_않고_바뀐_내용을_그대로_둔다(string change)
    {
        var (result, changed) = ApplyWhileChanging(() => FakeToolFile.Execute(ToolFile, change));

        Assert.Equal(ToolWriteStatus.PlanChanged, result.Status);
        Assert.Equal(changed, File.ReadAllBytes(ToolFile));
    }

    [Fact]
    public void 백업하는_동안_메뉴가_그_키를_쓰면_고치지_않는다()
    {
        var (result, unchanged) = ApplyWhileChanging(
            () => FakeToolFile.Execute(MenuFile, "UPDATE shortcutmenu SET shortcut = 'F13'"));

        Assert.Equal(ToolWriteStatus.PlanChanged, result.Status);
        Assert.Equal(unchanged, File.ReadAllBytes(ToolFile));
    }

    [Fact]
    public void 쓰기_전에_오류가_나면_다른_곳에서_바꾼_내용을_되돌리지_않는다()
    {
        var (result, changed) = ApplyWhileChanging(() => File.WriteAllText(ToolFile, "데이터베이스가 아닌 파일"));

        Assert.Equal(ToolWriteStatus.Failed, result.Status);
        Assert.Equal(changed, File.ReadAllBytes(ToolFile));
    }

    [Fact]
    public void 지원하는_버전이_아니면_시작하지_않는다()
    {
        AssertUnchanged(ToolWriteStatus.Refused, "1.x~5.x", Plan(), new CspInstall("CLIPStudioPaint.exe", new Version(6, 0)));
        Assert.Equal(ToolWriteStatus.Refused, new ToolWriter(Backups, () => false, _log).Apply(null, Settings, Plan()).Status);
        Assert.False(Directory.Exists(Backups));
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public void 버전_1이_아니어도_지원하는_버전이면_고친다(int major) =>
        Assert.Equal(ToolWriteStatus.Applied, Apply(Plan(), new CspInstall("CLIPStudioPaint.exe", new Version(major, 0))).Status);

    [Fact]
    public void CSP가_실행_중이면_시작하지_않는다()
    {
        AssertUnchanged(ToolWriteStatus.Refused, "실행 중", Plan(), isCspRunning: () => true);
    }

    [Fact]
    public void 백업하는_동안_CSP가_켜지면_고치지_않는다()
    {
        var calls = 0;

        AssertUnchanged(ToolWriteStatus.Failed, "실행 중", Plan(), isCspRunning: () => ++calls > 1);
    }

    [Fact]
    public void 저장을_마치지_못한_파일이나_문제가_있는_계획이면_시작하지_않는다()
    {
        AssertUnchanged(ToolWriteStatus.Refused, "문제", Plan() with { Problem = "문제" });

        var plan = Plan();
        File.WriteAllText(ToolFile + "-journal", "");
        AssertUnchanged(ToolWriteStatus.Refused, "저장을 마치지", plan);
    }

    [Fact]
    public void 백업하지_못하면_고치지_않는다()
    {
        // 백업 폴더가 있어야 할 자리에 파일이 있으면 만들 수 없다
        File.WriteAllText(Backups, "");

        AssertUnchanged(ToolWriteStatus.Failed, "백업하지 못해", Plan());
    }

    [Fact]
    public void 되돌리기_전에_CSP가_켜지면_파일을_건드리지_않고_백업_위치를_알린다()
    {
        FakeToolFile.Execute(
            ToolFile,
            "CREATE TRIGGER side AFTER UPDATE OF NodeShortCutKey ON Node BEGIN UPDATE Node SET NodeHidden = 1 WHERE NodeName = '마커'; END");
        var original = File.ReadAllBytes(ToolFile);
        var calls = 0;

        var result = Apply(Plan(), isCspRunning: () => ++calls > 2);

        Assert.Equal(ToolWriteStatus.RestoreFailed, result.Status);
        Assert.Equal(original, File.ReadAllBytes(Path.Combine(result.BackupFolder!, "EditImageTool.todb")));
    }

    /// <summary>백업을 마친 뒤 고치기 직전에 <paramref name="change"/>를 하고, 그때의 도구 파일 내용도 돌려준다.</summary>
    private (ToolWriteResult Result, byte[] Changed) ApplyWhileChanging(Action change)
    {
        var calls = 0;
        byte[] changed = [];
        var result = Apply(Plan(), isCspRunning: () =>
        {
            if (++calls == 2)
            {
                change();
                changed = File.ReadAllBytes(ToolFile);
            }

            return false;
        });
        return (result, changed);
    }

    private void AssertUnchanged(
        ToolWriteStatus status, string reason, BaseKeyPlan plan, CspInstall? install = null, Func<bool>? isCspRunning = null)
    {
        var original = File.ReadAllBytes(ToolFile);

        var result = Apply(plan, install, isCspRunning);

        Assert.Equal(status, result.Status);
        Assert.Contains(reason, result.Reason);
        Assert.Equal(original, File.ReadAllBytes(ToolFile));
    }

    private ToolWriteResult Apply(BaseKeyPlan plan, CspInstall? install = null, Func<bool>? isCspRunning = null) =>
        new ToolWriter(Backups, isCspRunning ?? (() => false), _log).Apply(install ?? Verified, Settings, plan);

    private BaseKeyPlan Plan()
    {
        var read = ToolReader.Read(ToolFile);
        var groups = read.Tools.SelectMany(tool => tool.Groups).Select(group => group.Uuid).ToList();
        return BaseKeyPlanner.Plan(read, MenuShortcutReader.Read(MenuFile), groups);
    }

    private string[] ReadLog()
    {
        Assert.True(_log.Close(TimeSpan.FromSeconds(30)));
        return File.ReadAllLines(Assert.Single(Directory.GetFiles(_log.Folder)));
    }
}

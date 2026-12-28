using System.IO;
using PaletteNudge.Csp;
using PaletteNudge.Logging;
using PaletteNudge.Setup;
using PaletteNudge.Strings;
using PaletteNudge.Tools;

namespace PaletteNudge.Tests.Tools;

/// <summary>처음 단축키 보관과 복원(settings-storage FR-015). 모두 임시 폴더의 시험용 파일로 시험한다.</summary>
public sealed class KeyRestoreTests : IDisposable
{
    private const int F13 = 49;
    private const int F14 = 50;

    private static readonly CspInstall Verified = new("CLIPStudioPaint.exe", new Version(1, 13, 2));

    private readonly string _root = Directory.CreateTempSubdirectory("paletteNudge-test-").FullName;
    private readonly LogService _log;
    private readonly OriginalKeys _original;

    public KeyRestoreTests()
    {
        _log = new LogService(Path.Combine(_root, "logs"));
        _original = new OriginalKeys(Backups, _log);
        CreateSettings(Settings);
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
    public void 처음_한_번만_보관하고_덮어쓰지_않는다()
    {
        var (tool, menu) = (File.ReadAllBytes(ToolFile), File.ReadAllBytes(MenuFile));
        Assert.Null(_original.FindToolFile(Settings));

        Assert.True(_original.Keep(Settings));
        SetKey("G펜", F13);
        Assert.True(_original.Keep(Settings));
        Assert.True(_original.Keep(Settings.ToUpperInvariant() + Path.DirectorySeparatorChar));

        var kept = _original.FindToolFile(Settings)!;
        Assert.Equal(tool, File.ReadAllBytes(kept));
        Assert.Equal(menu, File.ReadAllBytes(Path.Combine(Path.GetDirectoryName(kept)!, "default.khc")));
        Assert.Single(Directory.GetDirectories(Backups));
    }

    [Fact]
    public void 읽을_수_없는_파일은_남기지_않고_다음에_다시_보관한다()
    {
        var tool = File.ReadAllBytes(ToolFile);
        File.WriteAllText(ToolFile, "데이터베이스가 아닌 파일");
        Assert.False(_original.Keep(Settings));

        File.WriteAllBytes(ToolFile, tool);
        File.WriteAllText(ToolFile + "-journal", "");
        Assert.False(_original.Keep(Settings));
        File.Delete(ToolFile + "-journal");
        File.Move(MenuFile, MenuFile + ".old");
        Assert.False(_original.Keep(Settings));

        Assert.Null(_original.FindToolFile(Settings));
        Assert.Empty(Directory.GetDirectories(Backups));
        File.Move(MenuFile + ".old", MenuFile);
        Assert.True(_original.Keep(Settings));
    }

    [Fact]
    public void 이미_첫_설정_도움을_썼으면_읽을_수_있는_가장_오래된_백업을_처음_상태로_쓴다()
    {
        AddOldBackup("Tool-20261201-000000-000", broken: true);
        AddOldBackup("Tool-20261217-000000-000");
        SetKey("G펜", F13);
        AddOldBackup("Tool-20261218-000000-000");

        Assert.True(_original.Keep(Settings));

        Assert.Equal(0, KeyOf("G펜", _original.FindToolFile(Settings)!));
        var item = Assert.Single(Plan().Items);
        Assert.Equal(("G펜", F13, 0), (item.Name, item.CurrentKey, item.OriginalKey));

        // 다른 설정 폴더의 백업일 수 있어, 두 번째 폴더부터는 그 폴더의 파일을 보관한다
        var other = Path.Combine(_root, "other");
        CreateSettings(other);
        FakeToolFile.Execute(CspSettingsFolder.ToolFilePathIn(other), $"UPDATE Node SET NodeShortCutKey = {F14} WHERE NodeName = 'G펜'");
        Assert.True(_original.Keep(other));
        Assert.Equal(F14, KeyOf("G펜", _original.FindToolFile(other)!));
    }

    [Fact]
    public void CSP_버전이_바뀌면_따로_보관하고_그_버전의_값으로만_되돌린다()
    {
        FakeToolFile.AddVersion(ToolFile, 138);
        Assert.True(_original.Keep(Settings));
        var first = _original.FindToolFile(Settings)!;

        SetVersion(146);
        SetKey("G펜", 5);
        Assert.Equal(Ui.Get("restore.noOriginal"), Plan().Problem);
        Assert.True(_original.Keep(Settings));
        SetKey("G펜", F13);

        Assert.NotEqual(first, _original.FindToolFile(Settings));
        Assert.Equal((F13, 5), Assert.Single(Plan().Items) is var item ? (item.CurrentKey, item.OriginalKey) : default);
        Assert.Equal(ToolWriteStatus.Applied, Restore(Plan()).Status);
        Assert.Equal(5, KeyOf("G펜"));
        SetVersion(138);
        Assert.Equal(first, _original.FindToolFile(Settings));
    }

    [Theory]
    [InlineData(null, "v1")]
    [InlineData(138, "v1")]
    [InlineData(139, "v2-4")]
    [InlineData(144, "v2-4")]
    [InlineData(145, "v5")]
    [InlineData(146, "v5")]
    public void 보관_폴더는_도구_파일에_적힌_버전으로_나눈다(int? version, string group)
    {
        if (version is { } number)
        {
            FakeToolFile.AddVersion(ToolFile, number);
        }

        Assert.True(_original.Keep(Settings));

        Assert.EndsWith("-" + group, Assert.Single(Directory.GetDirectories(Backups)));
    }

    [Theory]
    [InlineData(146, 1)]
    [InlineData(138, 2)]
    public void 버전을_나누지_않은_옛_보관본은_버전이_같을_때만_쓴다(int keptVersion, int folders)
    {
        FakeToolFile.AddVersion(ToolFile, keptVersion);
        Assert.True(_original.Keep(Settings));
        var versioned = Assert.Single(Directory.GetDirectories(Backups));
        var unversioned = versioned[..versioned.LastIndexOf("-v", StringComparison.Ordinal)];
        Directory.Move(versioned, unversioned);
        SetVersion(146);

        Assert.True(_original.Keep(Settings));

        Assert.Equal(folders, Directory.GetDirectories(Backups).Length);
        Assert.True(Directory.Exists(unversioned));
        Assert.Equal(folders == 1, Path.GetDirectoryName(_original.FindToolFile(Settings)) == unversioned);
    }

    [Fact]
    public void 옛_보관본을_읽을_수_없으면_새로_보관하지_않고_고치지도_않는다()
    {
        Assert.True(_original.Keep(Settings));
        var versioned = Assert.Single(Directory.GetDirectories(Backups));
        var unversioned = versioned[..versioned.LastIndexOf("-v", StringComparison.Ordinal)];
        Directory.Move(versioned, unversioned);
        File.WriteAllText(Path.Combine(unversioned, Path.GetFileName(ToolFile)), "손상");

        Assert.False(_original.Keep(Settings));

        Assert.Equal(Ui.Get("restore.readFailed"), Plan().Problem);
        Assert.Single(Directory.GetDirectories(Backups));
    }

    [Fact]
    public void 버전이_다른_옛_백업은_처음_상태로_쓰지_않는다()
    {
        FakeToolFile.AddVersion(ToolFile, 138);
        AddOldBackup("Tool-20261217-000000-000");
        SetVersion(146);
        SetKey("G펜", F14);
        AddOldBackup("Tool-20261218-000000-000");
        SetKey("G펜", F13);

        Assert.True(_original.Keep(Settings));

        Assert.Equal(F14, KeyOf("G펜", _original.FindToolFile(Settings)!));
    }

    [Fact]
    public void 단축키만_되돌리고_보관_뒤에_생기거나_지운_서브툴과_다른_값은_그대로다()
    {
        FakeToolFile.Execute(ToolFile, "UPDATE Node SET NodeShortCutKey = NULL WHERE NodeName = '사인펜'");
        Assert.True(_original.Keep(Settings));
        SetKey("G펜", F13);
        SetKey("둥근 펜", 0);
        SetKey("사인펜", F14);
        SetKey("마커", 5);
        FakeToolFile.Execute(ToolFile, "UPDATE Node SET NodeName = '내 펜' WHERE NodeName = 'G펜'; DELETE FROM Node WHERE NodeName = '숨김'");
        FakeToolFile.AddNode(ToolFile, 20, "새 브러시", shortcutKey: 7);
        var menu = File.ReadAllBytes(MenuFile);
        var before = ToolFileSnapshot.Read(ToolFile);

        var plan = Plan();
        var result = Restore(plan);

        Assert.Equal(["마커", "둥근 펜", "내 펜", "사인펜"], plan.Items.Select(item => item.Name));
        Assert.Equal((ToolWriteStatus.Applied, ""), (result.Status, result.Reason));
        Assert.Equal((0, F13, 7, 0), (KeyOf("내 펜"), KeyOf("둥근 펜"), KeyOf("새 브러시"), KeyOf("마커")));
        var differences = ToolFileSnapshot.Read(ToolFile).DifferencesFrom(before);
        Assert.Equal(4, differences.Count);
        Assert.All(differences.Keys, cell => Assert.Equal("NodeShortCutKey", cell.Column));
        Assert.Contains("DBNull:", differences.Values);
        Assert.Equal(menu, File.ReadAllBytes(MenuFile));
        Assert.Empty(Plan().Items);
        Assert.Equal(ToolWriteStatus.NothingToChange, Restore(Plan()).Status);
    }

    [Fact]
    public void 앱이_지정한_기준_키가_없으면_되돌릴_것이_없다고_알리고_있으면_확인_화면으로_간다()
    {
        const string Nothing = "앱이 아직 CSP에 기준 키를 지정하지 않아 되돌릴 것이 없습니다";
        FakeToolFile.Execute(ToolFile, "UPDATE Node SET NodeShortCutKey = 0");
        Assert.Equal(Nothing, FindNothing());

        // 사용자가 처음부터 쓰던 F13은 앱이 지정한 키가 아니다
        SetKey("둥근 펜", F13);
        Assert.True(_original.Keep(Settings));
        SetKey("마커", 5);
        Assert.Equal(Nothing, FindNothing());

        // 사용자가 자기 F13을 F14로 바꿔도 마찬가지다
        SetKey("둥근 펜", F14);
        Assert.Equal(Nothing, FindNothing());
        SetKey("둥근 펜", F13);

        SetKey("G펜", F14);
        Assert.Equal("", FindNothing());

        // 처음 상태와 같으면 확인 화면이 그렇게 알린다
        SetKey("마커", 0);
        SetKey("G펜", 0);
        Assert.Equal("", FindNothing());

        string FindNothing() =>
            new KeyRestoreViewModel(Plan, () => false, plan => Restore(plan), _log).FindNothingToRestore(ToolReader.Read(ToolFile));
    }

    [Fact]
    public void 앱이_기준_키를_지정하기_전에_보관이_끝나_있고_복원하면_지정_전과_같다()
    {
        SetKey("둥근 펜", 0);
        var read = ToolReader.Read(ToolFile);
        var plan = BaseKeyPlanner.Plan(
            read, MenuShortcutReader.Read(MenuFile), read.Tools.SelectMany(tool => tool.Groups).Select(group => group.Uuid).ToList());

        Assert.Equal(ToolWriteStatus.Applied, Writer().Apply(Verified, Settings, plan).Status);
        Assert.Equal(F13, KeyOf("G펜"));
        Assert.Equal(ToolWriteStatus.Applied, Restore(Plan()).Status);

        Assert.Equal((0, 0), (KeyOf("G펜"), KeyOf("사인펜")));
    }

    [Fact]
    public void 새로_설치해_메뉴_단축키_표가_없는_CSP에서도_보관하고_기준_키를_지정한다()
    {
        File.Delete(MenuFile);
        FakeToolFile.CreateCleanMenu(MenuFile);
        var read = ToolReader.Read(ToolFile);
        var plan = BaseKeyPlanner.Plan(read, MenuShortcutReader.Read(MenuFile), [read.Tools[0].Groups[1].Uuid]);

        Assert.Equal("", plan.Problem);
        Assert.True(_original.Keep(Settings));
        Assert.Equal(ToolWriteStatus.Applied, Writer().Apply(Verified, Settings, plan).Status);
        Assert.Equal(F14, KeyOf("사인펜"));
        Assert.Equal(ToolWriteStatus.Applied, Restore(Plan()).Status);
    }

    [Fact]
    public void 처음_상태를_보관하지_못하면_기준_키도_지정하지_않는다()
    {
        var read = ToolReader.Read(ToolFile);
        var plan = BaseKeyPlanner.Plan(read, MenuShortcutReader.Read(MenuFile), [read.Tools[0].Groups[1].Uuid]);
        File.WriteAllText(MenuFile + "-journal", "");
        var before = File.ReadAllBytes(ToolFile);

        Assert.Equal(ToolWriteStatus.Failed, Writer().Apply(Verified, Settings, plan).Status);

        Assert.Equal(before, File.ReadAllBytes(ToolFile));
    }

    [Fact]
    public void 고칠_수_없는_상태면_시작하지_않는다()
    {
        Assert.Equal(Ui.Get("restore.noOriginal"), Plan().Problem);
        Assert.Equal(ToolWriteStatus.Refused, Restore(Plan()).Status);
        _original.Keep(Settings);
        SetKey("G펜", F13);
        var plan = Plan();

        Assert.Equal(ToolWriteStatus.Refused, Restore(plan, isCspRunning: true).Status);
        Assert.Equal(ToolWriteStatus.Refused, Writer().Restore(new CspInstall("CLIPStudioPaint.exe", new Version(6, 0)), Settings, plan).Status);
        SetKey("G펜", F14);
        Assert.Equal(ToolWriteStatus.PlanChanged, Restore(plan).Status);

        Assert.Equal(F14, KeyOf("G펜"));
        File.WriteAllText(_original.FindToolFile(Settings)!, "손상");
        Assert.Equal(Ui.Get("restore.readFailed"), Plan().Problem);
    }

    [Fact]
    public void 의도하지_않은_값이_바뀌면_고치기_전으로_되돌린다()
    {
        _original.Keep(Settings);
        SetKey("G펜", F13);
        FakeToolFile.Execute(
            ToolFile,
            "CREATE TRIGGER side AFTER UPDATE OF NodeShortCutKey ON Node BEGIN UPDATE Node SET NodeHidden = 1 WHERE NodeName = '마커'; END");
        var before = File.ReadAllBytes(ToolFile);

        Assert.Equal(ToolWriteStatus.Failed, Restore(Plan()).Status);

        Assert.Equal(before, File.ReadAllBytes(ToolFile));
    }

    [Fact]
    public async Task 화면은_바뀔_목록을_보이고_확인한_뒤_CSP가_꺼지면_되돌린다()
    {
        _original.Keep(Settings);
        SetKey("G펜", F13);
        var isRunning = true;
        var restore = new KeyRestoreViewModel(Plan, () => isRunning, plan => Restore(plan), _log);

        Assert.Equal((true, ""), (restore.CanConfirm, restore.ConfirmNotice));
        var row = Assert.Single(restore.Rows);
        Assert.Equal(("G펜", "F13 → 없음", false, false), (row.Title, row.Summary, row.CanExclude, row.HasSequences));

        await restore.ConfirmAsync();
        Assert.True(restore.IsWaiting);
        Assert.Equal(F13, KeyOf("G펜"));

        isRunning = false;
        await restore.ApplyIfCspExitedAsync();

        Assert.True(restore is { IsFinished: true, IsApplied: true, HasBackup: true });
        Assert.Equal(["G펜: F13 → 없음"], restore.AppliedItems);
        Assert.Equal(Ui.Get("restore.done"), restore.ResultText);
        Assert.Equal(0, KeyOf("G펜"));
        var again = new KeyRestoreViewModel(Plan, () => false, plan => Restore(plan), _log);
        Assert.Equal((false, Ui.Get("restore.nothingToDo")), (again.CanConfirm, again.ConfirmNotice));
    }

    [Fact]
    public async Task 도구_정보를_읽으면_목록을_알리기_전에_처음_상태를_보관한다()
    {
        var catalog = new ToolCatalog(_log, _original.Keep);
        catalog.Changed += (_, _) => Assert.True(catalog.IsReading || _original.FindToolFile(Settings) is not null);

        await catalog.UseFolderAsync(Settings);

        Assert.NotNull(catalog.LastReadAt);
        Assert.NotNull(_original.FindToolFile(Settings));

        FakeToolFile.AddVersion(ToolFile, 146);
        Assert.Null(_original.FindToolFile(Settings));
        await catalog.ReloadAsync();
        Assert.NotNull(_original.FindToolFile(Settings));
    }

    private static void CreateSettings(string folder)
    {
        var (tool, menu) = (CspSettingsFolder.ToolFilePathIn(folder), CspSettingsFolder.MenuShortcutPathIn(folder));
        Directory.CreateDirectory(Path.GetDirectoryName(tool)!);
        Directory.CreateDirectory(Path.GetDirectoryName(menu)!);
        FakeToolFile.CreatePens(tool);
        FakeToolFile.CreateMenu(menu, ("F1", 0));
    }

    private void AddOldBackup(string name, bool broken = false)
    {
        var folder = Directory.CreateDirectory(Path.Combine(Backups, name)).FullName;
        var copy = Path.Combine(folder, Path.GetFileName(ToolFile));
        File.Copy(ToolFile, copy);
        if (broken)
        {
            File.WriteAllText(copy, "손상");
        }
    }

    private void SetVersion(int version) => FakeToolFile.Execute(ToolFile, $"UPDATE Manager SET Version = {version}");

    private void SetKey(string name, int key) =>
        FakeToolFile.Execute(ToolFile, $"UPDATE Node SET NodeShortCutKey = {key} WHERE NodeName = '{name}'");

    private int KeyOf(string name, string? file = null) =>
        ToolReader.Read(file ?? ToolFile).KeyUsers.FirstOrDefault(user => user.Name == name)?.Key ?? 0;

    private KeyRestorePlan Plan() => KeyRestorePlan.Create(_original, Settings);

    private ToolWriter Writer(bool isCspRunning = false) => new(Backups, () => isCspRunning, _log);

    private ToolWriteResult Restore(KeyRestorePlan plan, bool isCspRunning = false) => Writer(isCspRunning).Restore(Verified, Settings, plan);
}

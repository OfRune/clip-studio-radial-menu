using System.IO;
using PaletteNudge.Logging;
using PaletteNudge.Setup;
using PaletteNudge.Tests.Tools;
using PaletteNudge.Tools;

namespace PaletteNudge.Tests.Setup;

public sealed class BaseKeySetupViewModelTests : IDisposable
{
    private const int LetterA = 1;
    private const int F13 = 49;

    private static readonly ToolWriteResult Applied = new(ToolWriteStatus.Applied, BackupFolder: "백업");

    private readonly string _root = Directory.CreateTempSubdirectory("paletteNudge-test-").FullName;
    private readonly LogService _log;
    private readonly List<BaseKeyPlan> _applied = [];

    private SubToolGroup[] _groups = [Group("펜", 0, 0, 0), Group("마커", LetterA, LetterA), Group("연필", 0)];
    private ColorPickKey? _colorKey;
    private bool _isCspRunning;
    private Func<ToolWriteResult> _result = () => Applied;

    public BaseKeySetupViewModelTests() => _log = new LogService(Path.Combine(_root, "logs"));

    public void Dispose()
    {
        Assert.True(_log.Close(TimeSpan.FromSeconds(30)));
        Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public void 그룹을_고르지_않고_바뀔_내용_확인에서_시작하며_넘긴_순서대로_키를_준다()
    {
        // 연필, 펜 순서로 넘기고, CSP에 없는 그룹은 건너뛴다
        var setup = CreateAtConfirm("연필", "없는 그룹", "펜");

        Assert.Equal(SetupStep.Confirm, setup.Step);
        Assert.Equal(["1번째 연필0에 F13 지정", "1번째 펜0에 F14 지정"], setup.Rows.Select(row => row.Summary));
        Assert.Equal("", setup.ConfirmNotice);
    }

    [Fact]
    public void 넘긴_그룹이_CSP에_하나도_없으면_확인하지_못하고_이유를_알린다()
    {
        var setup = CreateAtConfirm("없는 그룹");

        Assert.Equal((true, false), (setup.IsConfirming, setup.CanConfirm));
        Assert.Equal("기준 키를 지정할 그룹이 CSP에 없습니다", setup.ConfirmNotice);
    }

    [Fact]
    public void 확인_화면에_기준_서브툴과_키_순서와_없어지는_키를_보인다()
    {
        var setup = CreateAtConfirm("펜", "마커");

        Assert.True(setup.CanConfirm);
        Assert.Equal(["도구 › 펜", "도구 › 마커"], setup.Rows.Select(row => row.Title));
        Assert.Equal(["1번째 펜0에 F13 지정", "1번째 마커0에 F14 지정"], setup.Rows.Select(row => row.Summary));
        Assert.Equal(["펜0: F13", "펜1: F13 .", "펜2: F13 ,"], setup.Rows[0].Sequences);
        Assert.Equal((false, true), (setup.Rows[0].CanExclude, setup.Rows[1].CanExclude));
        Assert.Contains("단축키 A", setup.Rows[1].Warning);
        Assert.Empty(_applied);
    }

    [Fact]
    public async Task 제외한_그룹은_다시_읽은_계획에서도_빠진다()
    {
        var setup = CreateAtConfirm("펜", "마커");

        setup.Exclude("마커");

        Assert.Equal("도구 › 펜", Assert.Single(setup.Rows).Title);
        _result = () => new ToolWriteResult(ToolWriteStatus.PlanChanged, "바뀌었음");
        await setup.ConfirmAsync();
        Assert.Equal("도구 › 펜", Assert.Single(setup.Rows).Title);
    }

    [Fact]
    public async Task 새로_지정할_키가_없으면_확인하지_못한다()
    {
        _groups = [Group("펜", 0, F13)];
        var setup = CreateAtConfirm("펜");

        await setup.ConfirmAsync();

        Assert.True(setup.IsConfirming);
        Assert.Equal("새로 지정할 키가 없습니다", setup.ConfirmNotice);
        Assert.Contains("이미 F13", setup.Rows[0].Summary);
        Assert.Empty(_applied);
    }

    [Fact]
    public async Task CSP가_꺼질_때까지_기다렸다가_한_번만_고친다()
    {
        _isCspRunning = true;
        var setup = CreateAtConfirm("펜");

        await setup.ConfirmAsync();
        await setup.ApplyIfCspExitedAsync();
        Assert.True(setup.IsWaiting);
        Assert.Equal("", setup.NextText);
        Assert.Empty(_applied);

        _isCspRunning = false;
        await setup.ApplyIfCspExitedAsync();
        await setup.ApplyIfCspExitedAsync();

        Assert.Single(_applied);
        Assert.Contains("펜 버튼마다 세트 키를 지정하세요", setup.NextText);
        Assert.True(setup is { IsFinished: true, IsApplied: true, CanRetry: false, HasBackup: true });
        Assert.Equal(["도구 › 펜: 1번째 펜0에 F13 지정"], setup.AppliedItems);
        Assert.True(_log.Close(TimeSpan.FromSeconds(30)));
        Assert.Contains(
            "\"step\":\"confirm\"",
            Assert.Single(File.ReadAllLines(Assert.Single(Directory.GetFiles(_log.Folder)))));
    }

    [Fact]
    public async Task 고치는_동안에는_닫지_못한다()
    {
        var setup = CreateAtConfirm("펜");
        bool? canClose = null;
        _result = () =>
        {
            canClose = setup.CanClose;
            return Applied;
        };

        await setup.ConfirmAsync();

        Assert.Equal((false, true), (canClose, setup.CanClose));
    }

    [Fact]
    public async Task 확인한_뒤_도구가_바뀌었으면_새_계획을_다시_확인받는다()
    {
        var setup = CreateAtConfirm("펜", "연필");
        _groups = [Group("펜", 0, 0)];
        _result = () => new ToolWriteResult(ToolWriteStatus.PlanChanged, "바뀌었음");

        await setup.ConfirmAsync();

        Assert.True(setup.IsConfirming);
        Assert.Equal("바뀌었음", setup.ConfirmNotice);
        Assert.Equal("1번째 펜0에 F13 지정", Assert.Single(setup.Rows).Summary);

        _result = () => Applied;
        await setup.ConfirmAsync();
        Assert.True(setup.IsApplied);
        Assert.Equal(2, _applied[^1].Items[0].Group.SubTools.Count);
    }

    [Fact]
    public async Task 시작하려는데_CSP를_다시_켰으면_계속_기다린다()
    {
        var setup = CreateAtConfirm("펜");
        _result = () =>
        {
            _isCspRunning = true;
            return new ToolWriteResult(ToolWriteStatus.Refused, "실행 중");
        };

        await setup.ConfirmAsync();

        Assert.True(setup.IsWaiting);
    }

    [Fact]
    public async Task 실패하면_이유와_백업_위치를_보이고_다시_시도할_수_있다()
    {
        var setup = CreateAtConfirm("펜");
        _result = () => new ToolWriteResult(ToolWriteStatus.Failed, "실패", "백업");

        await setup.ConfirmAsync();

        Assert.Equal(("실패", "백업", true), (setup.ResultText, setup.BackupFolder, setup.CanRetry));
        Assert.Empty(setup.AppliedItems);

        await setup.RetryAsync();
        Assert.True(setup.IsConfirming);
        Assert.Single(setup.Rows);
    }

    [Fact]
    public async Task 넘긴_그룹이_모두_없어지면_확인하지_못하고_이유를_알린다()
    {
        var setup = CreateAtConfirm("펜");
        _groups = [Group("연필", 0)];
        _result = () => new ToolWriteResult(ToolWriteStatus.PlanChanged, "바뀌었음");

        await setup.ConfirmAsync();

        Assert.Equal((true, false), (setup.IsConfirming, setup.CanConfirm));
        Assert.Equal("기준 키를 지정할 그룹이 CSP에 없습니다", setup.ConfirmNotice);
    }

    [Fact]
    public async Task 되돌리지_못했으면_다시_시도하지_못한다()
    {
        var setup = CreateAtConfirm("펜");
        _result = () => new ToolWriteResult(ToolWriteStatus.RestoreFailed, "되돌리지 못함", "백업");

        await setup.ConfirmAsync();

        Assert.Equal((true, false), (setup.IsFinished, setup.CanRetry));
    }

    [Fact]
    public async Task 예상하지_못한_오류가_나도_결과를_알린다()
    {
        var setup = CreateAtConfirm("펜");
        _result = () => throw new InvalidOperationException();

        await setup.ConfirmAsync();

        Assert.True(setup.IsFinished);
        Assert.Contains("오류", setup.ResultText);
    }

    [Fact]
    public async Task 화면색_추출_단축키를_기준_키와_한_번에_지정한다()
    {
        _colorKey = Assignable;
        var setup = CreateAtConfirm("펜");

        Assert.Equal(("화면색 추출", "Ctrl+Alt+Shift+F24 지정", "", false), Describe(setup.Rows[^1]));

        await setup.ConfirmAsync();

        Assert.Equal(_colorKey, Assert.Single(_applied).ColorKey);
        Assert.Equal(["도구 › 펜: 1번째 펜0에 F13 지정", "화면색 추출: Ctrl+Alt+Shift+F24 지정"], setup.AppliedItems);
        Assert.Equal("", setup.ResultNotice);
    }

    [Fact]
    public void 기준_키가_모두_준비되었거나_그룹이_없어도_화면색_추출_단축키를_지정할_수_있다()
    {
        _groups = [Group("펜", F13)];
        _colorKey = Assignable;

        Assert.Equal((true, ""), (CreateAtConfirm("펜").CanConfirm, CreateAtConfirm("펜").ConfirmNotice));
        Assert.Equal((true, ""), (CreateAtConfirm("없는 그룹").CanConfirm, CreateAtConfirm("없는 그룹").ConfirmNotice));
    }

    [Fact]
    public void 이미_단축키가_있으면_보이지_않고_바꿀_것으로_세지_않는다()
    {
        _groups = [Group("펜", F13)];
        _colorKey = new ColorPickKey(ColorPickKeyState.Assigned, new MenuShortcut(ColorPickKey.Command, "K", 3));

        var setup = CreateAtConfirm("펜");

        Assert.Single(setup.Rows);
        Assert.Equal((false, "새로 지정할 키가 없습니다"), (setup.CanConfirm, setup.ConfirmNotice));
    }

    [Fact]
    public void 기준_키와_화면색_추출_단축키가_모두_있을_때만_고칠_것이_없다고_본다()
    {
        var assigned = new ColorPickKey(ColorPickKeyState.Assigned, new MenuShortcut(ColorPickKey.Command, "K", 3));
        bool IsDone(ColorPickKey? colorKey, params SubToolGroup[] groups)
        {
            (_groups, _colorKey) = (groups, colorKey);
            return CreateAtConfirm("펜", "연필").IsAlreadyDone;
        }

        Assert.True(IsDone(assigned, Group("펜", 0, LetterA), Group("연필", F13)));
        Assert.False(IsDone(assigned, Group("펜", LetterA), Group("연필", 0)));
        Assert.False(IsDone(Assignable, Group("펜", LetterA)));
        Assert.False(IsDone(new ColorPickKey(ColorPickKeyState.NoTable), Group("펜", LetterA)));
        // 기준 키가 겹쳐 쓸 수 없는 그룹은 이유를 보여야 한다
        Assert.False(IsDone(assigned, Group("펜", F13), Group("연필", F13)));
        Assert.False(IsDone(assigned));
    }

    [Fact]
    public void 다른_키를_지정하면_이유를_알린다()
    {
        _colorKey = new ColorPickKey(ColorPickKeyState.Assignable, new MenuShortcut(ColorPickKey.Command, "F23", 7));

        var row = CreateAtConfirm("펜").Rows[^1];

        Assert.Equal("Ctrl+Alt+Shift+F23 지정", row.Summary);
        Assert.Contains("Ctrl+Alt+Shift+F24", row.Notice);
        Assert.Contains("F23", row.Notice);
    }

    [Theory]
    [InlineData(ColorPickKeyState.NoTable, "단축키 설정 창을 열고 OK")]
    [InlineData(ColorPickKeyState.NoRow, "목록에 화면색 추출이 없습니다")]
    [InlineData(ColorPickKeyState.NoFreeKey, "모두 쓰고 있습니다")]
    [InlineData(ColorPickKeyState.Unreadable, "읽지 못했습니다")]
    public async Task 화면색_추출_단축키를_지정할_수_없어도_기준_키는_지정하고_이유를_알린다(object state, string reason)
    {
        _colorKey = new ColorPickKey((ColorPickKeyState)state);
        var setup = CreateAtConfirm("펜");

        Assert.True(setup.CanConfirm);
        Assert.Contains(reason, setup.Rows[^1].Summary);

        await setup.ConfirmAsync();

        Assert.Equal(["도구 › 펜: 1번째 펜0에 F13 지정"], setup.AppliedItems);
        Assert.Contains(reason, setup.ResultNotice);
    }

    [Fact]
    public async Task 단축키_표만_기다리면_표가_생겼을_때_이어서_지정할_수_있다()
    {
        _groups = [Group("펜", F13)];
        _colorKey = new ColorPickKey(ColorPickKeyState.NoTable);
        var setup = CreateAtConfirm("펜");
        Assert.Equal((false, ""), (setup.CanConfirm, setup.ConfirmNotice));

        await setup.RefreshAsync();
        Assert.False(setup.CanConfirm);

        _colorKey = Assignable;
        await setup.RefreshAsync();

        Assert.True(setup.CanConfirm);
        Assert.Equal("Ctrl+Alt+Shift+F24 지정", setup.Rows[^1].Summary);
    }

    [Fact]
    public async Task 확인할_내용이_있으면_보는_동안_계획을_바꾸지_않는다()
    {
        _colorKey = new ColorPickKey(ColorPickKeyState.NoTable);
        var setup = CreateAtConfirm("펜");

        _colorKey = Assignable;
        await setup.RefreshAsync();

        Assert.Contains("단축키 설정 창", setup.Rows[^1].Summary);
    }

    private static ColorPickKey Assignable { get; } =
        new(ColorPickKeyState.Assignable, new MenuShortcut(ColorPickKey.Command, "F24", 7));

    private static (string, string, string, bool) Describe(PlanRow row) => (row.Title, row.Summary, row.Notice, row.CanExclude);

    private static SubToolGroup Group(string name, params int[] keys) =>
        new(name, name, keys.Select((key, index) => new SubTool($"{name}{index}", $"{name}{index}", key)).ToList());

    private BaseKeySetupViewModel CreateAtConfirm(params string[] uuids) => new(
        new SetupSource(FakeRead.Of(_groups), new HashSet<string>(), _colorKey),
        uuids,
        () => new SetupSource(FakeRead.Of(_groups), new HashSet<string>(), _colorKey),
        () => _isCspRunning,
        plan =>
        {
            _applied.Add(plan);
            return _result();
        },
        _log);
}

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
        Assert.Empty(_applied);

        _isCspRunning = false;
        await setup.ApplyIfCspExitedAsync();
        await setup.ApplyIfCspExitedAsync();

        Assert.Single(_applied);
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
        _groups = [Group("펜", LetterA, 0)];
        _result = () => new ToolWriteResult(ToolWriteStatus.PlanChanged, "바뀌었음");

        await setup.ConfirmAsync();

        Assert.True(setup.IsConfirming);
        Assert.Equal("바뀌었음", setup.ConfirmNotice);
        Assert.Equal("2번째 펜1에 F13 지정", Assert.Single(setup.Rows).Summary);

        _result = () => Applied;
        await setup.ConfirmAsync();
        Assert.True(setup.IsApplied);
        Assert.Equal(1, _applied[^1].Items[0].Base?.Index);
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

    private static SubToolGroup Group(string name, params int[] keys) =>
        new(name, name, keys.Select((key, index) => new SubTool($"{name}{index}", $"{name}{index}", key)).ToList());

    private BaseKeySetupViewModel CreateAtConfirm(params string[] uuids) => new(
        FakeRead.Of(_groups),
        new HashSet<string>(),
        uuids,
        () => (FakeRead.Of(_groups), new HashSet<string>()),
        () => _isCspRunning,
        plan =>
        {
            _applied.Add(plan);
            return _result();
        },
        _log);
}

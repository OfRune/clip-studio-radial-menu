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
        _log.Dispose();
        Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public void 그룹을_고르기_전에는_넘어가지_못한다()
    {
        var setup = Create();

        setup.GoToConfirm();

        Assert.True(setup.IsChoosing);
        Assert.Equal("0개 고름 (최대 12개)", setup.SelectedText);
        Assert.Equal("펜 (기준 키 없음)", setup.Tools[0].Groups[0].Text);
    }

    [Fact]
    public void 열두_개를_고르면_더_고르지_못하고_하나를_빼면_다시_고를_수_있다()
    {
        _groups = Enumerable.Range(0, 13).Select(index => Group($"g{index}", 0)).ToArray();
        var setup = Create();
        var groups = setup.Tools[0].Groups;

        Select(setup, groups.Take(12).Select(group => group.Uuid).ToArray());

        Assert.False(groups[12].CanChange);
        Assert.True(groups[0].CanChange);
        Assert.Contains("더 고를 수 없습니다", setup.SelectedText);

        groups[0].IsSelected = false;
        Assert.True(groups[12].CanChange);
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
    public void 제외한_그룹은_계획에서_빠지고_고르기_화면에도_반영된다()
    {
        var setup = CreateAtConfirm("펜", "마커");

        setup.Exclude("마커");

        Assert.Equal("도구 › 펜", Assert.Single(setup.Rows).Title);
        setup.GoBackToChoose();
        Assert.Equal([true, false, false], setup.Tools[0].Groups.Select(group => group.IsSelected));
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
    public async Task 고른_그룹이_모두_없어지면_다시_고르라고_안내한다()
    {
        var setup = CreateAtConfirm("펜");
        _groups = [Group("연필", 0)];
        _result = () => new ToolWriteResult(ToolWriteStatus.PlanChanged, "바뀌었음");

        await setup.ConfirmAsync();

        Assert.Equal((true, false), (setup.IsConfirming, setup.CanConfirm));
        Assert.Contains("다시 골라", setup.ConfirmNotice);
        setup.GoBackToChoose();
        Assert.Equal("연필 (기준 키 없음)", Assert.Single(setup.Tools[0].Groups).Text);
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

    private static void Select(BaseKeySetupViewModel setup, params string[] uuids)
    {
        foreach (var group in setup.Tools.SelectMany(tool => tool.Groups).Where(group => uuids.Contains(group.Uuid)))
        {
            group.IsSelected = true;
        }
    }

    private BaseKeySetupViewModel CreateAtConfirm(params string[] uuids)
    {
        var setup = Create();
        Select(setup, uuids);
        setup.GoToConfirm();
        return setup;
    }

    private BaseKeySetupViewModel Create() => new(
        FakeRead.Of(_groups),
        new HashSet<string>(),
        () => (FakeRead.Of(_groups), new HashSet<string>()),
        () => _isCspRunning,
        plan =>
        {
            _applied.Add(plan);
            return _result();
        },
        _log);
}

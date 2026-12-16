using PaletteNudge.Csp;

namespace PaletteNudge.Tests.Csp;

public class CspStatusViewModelTests
{
    private static readonly CspInstall V1 = new(@"C:\A\CLIPStudioPaint.exe", new Version(1, 13, 2));
    private static readonly CspInstall V3 = new(@"D:\B\CLIPStudioPaint.exe", new Version(3, 0, 1));

    [Fact]
    public void 찾기_전과_찾지_못했을_때를_구분해서_알린다()
    {
        var status = new CspStatusViewModel();
        Assert.Equal("CSP를 찾는 중입니다", status.PathText);

        status.Show([], []);

        Assert.Equal("CSP를 찾지 못했습니다", status.PathText);
        Assert.Equal("-", status.VersionText);
        Assert.Equal("", status.WarningText);
    }

    [Fact]
    public void 하나를_찾으면_경로와_버전을_보이고_고르기는_숨긴다()
    {
        var status = new CspStatusViewModel();

        status.Show([V1], []);

        Assert.Equal(V1.ExePath, status.PathText);
        Assert.Equal("1.13.2", status.VersionText);
        Assert.Equal("", status.WarningText);
        Assert.False(status.HasChoice);
    }

    [Fact]
    public void 여러_개면_고를_수_있고_고른_것에_맞춰_경고가_바뀐다()
    {
        var status = new CspStatusViewModel();
        status.Show([V1, V3], []);
        Assert.True(status.HasChoice);
        Assert.Equal(V1, status.Selected);

        var notified = false;
        status.PropertyChanged += (_, _) => notified = true;
        status.Selected = V3;

        Assert.True(notified);
        Assert.Equal("3.0.1", status.VersionText);
        Assert.Equal("지원이 확인되지 않은 버전입니다", status.WarningText);
    }

    [Fact]
    public void 버전을_읽지_못하면_확인되지_않은_버전으로_알린다()
    {
        var status = new CspStatusViewModel();

        status.Show([V1 with { Version = null }], []);

        Assert.Equal("확인하지 못함", status.VersionText);
        Assert.Equal("지원이 확인되지 않은 버전입니다", status.WarningText);
    }

    [Theory]
    [InlineData((int)ToolFileState.Supported, true, "")]
    [InlineData((int)ToolFileState.Unsupported, false, "지원하지 않는 구조입니다")]
    [InlineData((int)ToolFileState.Unreadable, false, "도구 파일을 읽지 못했습니다")]
    public void 도구_파일_구조로_읽기_가능_여부를_정한다(int state, bool canRead, string warning)
    {
        var status = new CspStatusViewModel();

        status.Show([V3], [new CspSettingsFolder(@"C:\S", (ToolFileState)state)]);

        Assert.Equal(canRead, status.CanReadTools);
        Assert.Equal(warning, status.FolderWarningText);
        Assert.Equal(@"C:\S", status.FolderText);
    }

    [Fact]
    public void 설정_폴더가_여러_개면_첫_번째가_기본이고_바꿀_수_있다()
    {
        var recent = new CspSettingsFolder(@"C:\Recent", ToolFileState.Supported);
        var old = new CspSettingsFolder(@"C:\Old", ToolFileState.Unsupported);
        var status = new CspStatusViewModel();
        status.Show([V1], [recent, old]);
        Assert.True(status.HasFolderChoice);
        Assert.Equal(recent, status.SelectedFolder);

        status.SelectedFolder = old;

        Assert.False(status.CanReadTools);
    }

    [Fact]
    public void 설정_폴더가_없으면_알리고_읽기를_막는다()
    {
        var status = new CspStatusViewModel();

        status.Show([V1], []);

        Assert.Equal("CSP 설정 폴더를 찾지 못했습니다", status.FolderText);
        Assert.False(status.CanReadTools);
    }
}

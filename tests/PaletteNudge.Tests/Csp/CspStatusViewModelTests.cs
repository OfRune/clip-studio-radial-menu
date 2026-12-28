using System.IO;
using PaletteNudge.Csp;

namespace PaletteNudge.Tests.Csp;

public sealed class CspStatusViewModelTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("paletteNudge-test-").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private static readonly CspInstall V1 = new(@"C:\A\CLIPStudioPaint.exe", new Version(1, 13, 2));
    private static readonly CspInstall V6 = new(@"D:\B\CLIPStudioPaint.exe", new Version(6, 0, 1));

    [Fact]
    public void 찾기_전과_찾지_못했을_때를_구분해서_알린다()
    {
        var status = new CspStatusViewModel();
        Assert.Equal("CSP를 찾는 중입니다", status.PathText);

        status.Show(null, []);

        Assert.Equal("CSP를 찾지 못했습니다", status.PathText);
        Assert.Equal((status.PathText, false), (status.TitleText, status.IsConnected));
        Assert.Equal("-", status.VersionText);
        Assert.Contains("직접 지정", status.WarningText);
    }

    [Fact]
    public void 찾으면_경로와_버전을_보이고_화면에_알린다()
    {
        var status = new CspStatusViewModel();
        var notified = false;
        status.PropertyChanged += (_, _) => notified = true;

        status.Show(V1, []);

        Assert.Equal(V1.ExePath, status.PathText);
        Assert.Equal("1.13.2", status.VersionText);
        Assert.Equal("", status.WarningText);
        Assert.True(notified);
    }

    [Fact]
    public void CSP는_있는데_설정_폴더가_없으면_한_번_실행하라고_알리고_폴더가_생기기를_기다린다()
    {
        var status = new CspStatusViewModel();
        Assert.False(status.IsWaitingForFolder);
        status.Show(null, []);
        Assert.False(status.IsWaitingForFolder);

        status.Show(V1, []);

        Assert.Contains("CSP를 한 번 실행했다가 종료해 주세요", status.FolderText);
        Assert.True(status.IsWaitingForFolder);
        status.StartDetecting();
        Assert.False(status.IsWaitingForFolder);
        status.Show(V1, [new CspSettingsFolder(@"C:\S", ToolFileState.Unreadable)]);
        Assert.True(status.IsWaitingForFolder);
        Assert.Equal(("CSP 설정 폴더를 확인해 주세요", false), (status.TitleText, status.IsConnected));
        status.Show(V1, [new CspSettingsFolder(@"C:\S", ToolFileState.Supported)]);
        Assert.Equal(("CSP와 연결되었습니다", true), (status.TitleText, status.IsConnected));
        Assert.False(status.IsWaitingForFolder);
    }

    [Fact]
    public void 지원하지_않는_버전이면_경고한다()
    {
        var status = new CspStatusViewModel();

        status.Show(V6, []);

        Assert.Equal("6.0.1", status.VersionText);
        Assert.Equal("지원이 확인되지 않은 버전입니다", status.WarningText);
    }

    [Fact]
    public void 버전을_읽지_못하면_확인되지_않은_버전으로_알린다()
    {
        var status = new CspStatusViewModel();

        status.Show(V1 with { Version = null }, []);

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

        status.Show(V6, [new CspSettingsFolder(@"C:\S", (ToolFileState)state)]);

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
        status.Show(V1, [recent, old]);
        Assert.True(status.HasFolderChoice);
        Assert.Equal(recent, status.SelectedFolder);

        status.SelectedFolder = old;

        Assert.False(status.CanReadTools);
        Assert.Equal(old.FolderPath, status.ManualFolder);
    }

    [Fact]
    public void 실행_파일을_직접_지정하면_경로를_기억한다()
    {
        var status = new CspStatusViewModel();
        var exe = CreateFile(CspLocator.ExeName);

        Assert.True(status.TrySetManualExe(exe));
        Assert.Equal(exe, status.ManualExePath);
        Assert.Equal("", status.ExeErrorText);
    }

    [Fact]
    public void 쓸_수_없는_실행_파일은_이유를_알리고_기존_지정을_지킨다()
    {
        var status = new CspStatusViewModel();
        var exe = CreateFile(CspLocator.ExeName);
        status.TrySetManualExe(exe);

        Assert.False(status.TrySetManualExe(CreateFile("CLIPStudio.exe")));
        Assert.Contains("파일이 아니라서", status.ExeErrorText);
        Assert.False(status.TrySetManualExe(Path.Combine(_root, "없음", CspLocator.ExeName)));
        Assert.Contains("파일이 없어서", status.ExeErrorText);
        Assert.Equal(exe, status.ManualExePath);
    }

    [Fact]
    public void 설정_폴더는_도구_파일이_있어야_지정된다()
    {
        var status = new CspStatusViewModel();

        Assert.False(status.TrySetManualFolder(Path.Combine(_root, "없음")));
        Assert.Contains("폴더가 없어서", status.FolderErrorText);
        Assert.False(status.TrySetManualFolder(_root));
        Assert.Contains("설정 폴더가 아니라서", status.FolderErrorText);
        Assert.Null(status.ManualFolder);

        CreateFile(@"Tool\EditImageTool.todb");
        Assert.True(status.TrySetManualFolder(_root));
        Assert.Equal(_root, status.ManualFolder);
        Assert.Equal("", status.FolderErrorText);
    }

    [Fact]
    public void 직접_지정한_것이_없어지면_자동으로_찾았다고_알린다()
    {
        var status = new CspStatusViewModel();
        status.TrySetManualExe(CreateFile(CspLocator.ExeName));

        status.Show(V1, []);
        Assert.Contains("자동으로 찾았습니다", status.ExeErrorText);

        status.Show(V1 with { ExePath = status.ManualExePath! }, []);
        Assert.Equal("", status.ExeErrorText);
    }

    [Fact]
    public void 직접_지정이_있을_때만_취소할_수_있고_취소하면_모두_지운다()
    {
        var status = new CspStatusViewModel();
        Assert.False(status.CanClearManual);

        status.TrySetManualExe(CreateFile(CspLocator.ExeName));
        Assert.True(status.CanClearManual);
        CreateFile(@"Tool\EditImageTool.todb");
        status.TrySetManualFolder(_root);

        status.ClearManual();

        Assert.Null(status.ManualExePath);
        Assert.Null(status.ManualFolder);
        Assert.False(status.CanClearManual);

        status.Show(V1, []);
        Assert.Equal("", status.ExeErrorText);
        Assert.Equal("", status.FolderErrorText);
    }

    [Fact]
    public void 찾는_동안에는_다시_찾을_수_없다()
    {
        var status = new CspStatusViewModel();

        status.TrySetManualExe(CreateFile(CspLocator.ExeName));
        status.StartDetecting();
        Assert.False(status.CanDetect);
        Assert.False(status.CanClearManual);

        status.Show(null, []);
        Assert.True(status.CanDetect);
    }

    [Fact]
    public void 찾다가_오류가_나면_알리고_앞선_결과를_지키며_다시_찾을_수_있다()
    {
        var status = new CspStatusViewModel();
        status.Show(V1, []);
        status.StartDetecting();

        status.ShowFailure("이유");

        Assert.Contains("이유", status.ExeErrorText);
        Assert.Equal(V1, status.Install);
        Assert.True(status.CanDetect);
    }

    [Fact]
    public void 설정_폴더가_없으면_알리고_읽기를_막는다()
    {
        var status = new CspStatusViewModel();

        status.Show(null, []);

        Assert.StartsWith("CSP 설정 폴더를 찾지 못했습니다", status.FolderText);
        Assert.False(status.CanReadTools);
    }

    private string CreateFile(string name)
    {
        var path = Path.Combine(_root, name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, "");
        return path;
    }
}

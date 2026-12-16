using System.IO;
using PaletteNudge.Csp;

namespace PaletteNudge.Tests.Csp;

public sealed class CspLocatorTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("paletteNudge-test-").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Theory]
    [InlineData(@"C:\Program Files\CELSYS\CLIP STUDIO PAINT\CLIPStudioPaint.exe ""%1""", @"C:\Program Files\CELSYS\CLIP STUDIO PAINT\CLIPStudioPaint.exe")]
    [InlineData(@"""D:\My Apps\CLIPStudioPaint.exe"" ""%1""", @"D:\My Apps\CLIPStudioPaint.exe")]
    [InlineData(@"C:\CELSYS\CLIPStudio.exe -url ""%1""", @"C:\CELSYS\CLIPStudio.exe")]
    [InlineData(@"C:\a.exe.old\CLIPStudio.EXE", @"C:\a.exe.old\CLIPStudio.EXE")]
    [InlineData(@"""C:\닫는 따옴표 없음.exe", null)]
    [InlineData("rundll32", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void 실행_명령에서_실행_파일_경로만_꺼낸다(string? command, string? expected)
    {
        Assert.Equal(expected, CspLocator.ParseExePath(command));
    }

    [Fact]
    public void 실행_중인_CSP의_경로를_찾는다()
    {
        var exe = CreateExe("running");

        Assert.Equal(exe, Find(new FakeClues { Running = () => [exe] }));
    }

    [Fact]
    public void clip_파일_연결로_기본_폴더가_아닌_곳도_찾는다()
    {
        var exe = CreateExe(@"다른 드라이브\그림 도구");

        Assert.Equal(exe, Find(new FakeClues { ClipFile = $"{exe} \"%1\"" }));
    }

    [Fact]
    public void clipstudio_주소_연결에서_옆_폴더의_Paint를_찾는다()
    {
        var exe = CreateExe(@"CSP\CLIP STUDIO PAINT");
        var launcher = Path.Combine(_root, @"CSP\CLIP STUDIO\CLIPStudio.exe");

        Assert.Equal(exe, Find(new FakeClues { ClipStudioUrl = $"{launcher} -url \"%1\"" }));
    }

    [Fact]
    public void 제거_정보와_기본_폴더는_아래_폴더까지_검색한다()
    {
        var exe = CreateExe(@"A\CLIP STUDIO 1.5\CLIP STUDIO PAINT");
        var folder = Path.Combine(_root, "A");

        Assert.Equal(exe, Find(new FakeClues { Uninstall = [folder] }));
        Assert.Equal(exe, Find(new FakeClues { Defaults = [Path.Combine(_root, "없는 폴더"), folder] }));
    }

    [Fact]
    public void 앞선_단서에서_찾은_것을_쓴다()
    {
        var first = CreateExe("first");
        var second = CreateExe("second");

        Assert.Equal(first, Find(new FakeClues { Running = () => [first], ClipFile = second }));
    }

    [Fact]
    public void 직접_지정한_경로를_실행_중인_CSP보다_먼저_쓴다()
    {
        var manual = CreateExe("manual");
        var running = CreateExe("running");
        var locator = new CspLocator(new FakeClues { Running = () => [running] });

        Assert.Equal(manual, locator.FindInstall(manual)?.ExePath);

        File.Delete(manual);
        Assert.Equal(running, locator.FindInstall(manual)?.ExePath);
    }

    [Fact]
    public void 파일이_없거나_이름이_다르면_인정하지_않는다()
    {
        var other = Path.Combine(_root, "CLIPStudio.exe");
        File.WriteAllText(other, "");

        Assert.Null(Find(new FakeClues
        {
            Running = () => [other],
            ClipFile = Path.Combine(_root, "없음", CspLocator.ExeName),
        }));
    }

    public static TheoryData<Exception> ReadFailures =>
        [new UnauthorizedAccessException(), new IOException(), new InvalidOperationException(), new ArgumentException(), new System.ComponentModel.Win32Exception()];

    [Theory]
    [MemberData(nameof(ReadFailures), DisableDiscoveryEnumeration = true)]
    public void 단서_하나를_읽지_못해도_나머지로_찾는다(Exception failure)
    {
        var exe = CreateExe("ok");

        Assert.Equal(exe, Find(new FakeClues
        {
            Running = () => throw failure,
            ClipFile = exe,
        }));
    }

    [Fact]
    public void 제거_정보의_경로가_잘못돼도_기본_폴더에서_찾는다()
    {
        var exe = CreateExe("ok");

        Assert.Equal(exe, Find(new FakeClues { Uninstall = ["", "C:\\잘못된\0경로"], Defaults = [_root] }));
    }

    [Fact]
    public void 실행_파일의_파일_버전을_읽는다()
    {
        // 버전 정보가 있는 Windows 실행 파일을 CSP 이름으로 복사해 확인한다
        var source = Path.Combine(Environment.SystemDirectory, "notepad.exe");
        var exe = Path.Combine(_root, CspLocator.ExeName);
        File.Copy(source, exe);

        var install = new CspLocator(new FakeClues { ClipFile = exe }).FindInstall();

        Assert.Equal(Environment.OSVersion.Version.Major, install?.Version?.Major);
    }

    [Fact]
    public void 버전_정보가_없으면_null이고_확인된_버전이_아니다()
    {
        var exe = CreateExe("no-version");

        var install = new CspLocator(new FakeClues { ClipFile = exe }).FindInstall();

        Assert.NotNull(install);
        Assert.Null(install.Version);
        Assert.False(install.IsVerifiedVersion);
    }

    [Fact]
    public void 설치_폴더의_기본_단축키_파일을_언어_폴더까지_찾는다()
    {
        var exe = CreateExe("CSP");
        var korean = Directory.CreateDirectory(Path.Combine(_root, @"CSP\Settings\PAINT\WorkSpace\Win\korean")).FullName;
        var preset = Path.Combine(korean, "presetWin_1.spws");
        File.WriteAllText(preset, "");
        File.WriteAllText(Path.Combine(korean, "other.spws"), "");

        var install = new CspLocator(new FakeClues { ClipFile = exe }).FindInstall();

        Assert.Equal([preset], install?.PresetFiles);
    }

    private static string? Find(ICspInstallClues clues) => new CspLocator(clues).FindInstall()?.ExePath;

    private string CreateExe(string folder)
    {
        var directory = Directory.CreateDirectory(Path.Combine(_root, folder));
        var exe = Path.Combine(directory.FullName, CspLocator.ExeName);
        File.WriteAllText(exe, "");
        return exe;
    }

    private sealed class FakeClues : ICspInstallClues
    {
        public Func<IEnumerable<string>> Running { get; init; } = () => [];
        public string? ClipFile { get; init; }
        public string? ClipStudioUrl { get; init; }
        public IEnumerable<string> Uninstall { get; init; } = [];
        public IEnumerable<string> Defaults { get; init; } = [];

        public IEnumerable<string> RunningExePaths() => Running();
        public string? ClipFileOpenCommand() => ClipFile;
        public string? ClipStudioUrlOpenCommand() => ClipStudioUrl;
        public IEnumerable<string> UninstallLocations() => Uninstall;
        public IEnumerable<string> DefaultFolders() => Defaults;
    }
}

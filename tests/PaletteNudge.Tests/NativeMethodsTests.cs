namespace PaletteNudge.Tests;

public class NativeMethodsTests
{
    [Fact]
    public void 프로세스의_실행_파일_경로를_읽는다()
    {
        Assert.Equal(Environment.ProcessPath, NativeMethods.GetProcessImagePath((uint)Environment.ProcessId), ignoreCase: true);
    }

    [Fact]
    public void 없는_프로세스면_null이다()
    {
        Assert.Null(NativeMethods.GetProcessImagePath(uint.MaxValue));
    }
}

using PaletteNudge.Csp;

namespace PaletteNudge.Tests.Csp;

public class CspProcessTests
{
    private const uint Medium = 0x2000;
    private const uint High = 0x3000;

    [Fact]
    public void CSP의_권한이_앱보다_높을_때만_키가_막힌다고_본다()
    {
        Assert.True(CspProcess.BlocksKeys([Medium, High], Medium));
        Assert.False(CspProcess.BlocksKeys([Medium], Medium));
        Assert.False(CspProcess.BlocksKeys([High], High));
        Assert.False(CspProcess.BlocksKeys([Medium], High));
    }

    [Fact]
    public void 실행_중이_아니거나_권한을_조회하지_못하면_막힌다고_보지_않는다()
    {
        Assert.False(CspProcess.BlocksKeys([], Medium));
        Assert.False(CspProcess.BlocksKeys([null], Medium));
        Assert.False(CspProcess.BlocksKeys([High], null));
    }
}

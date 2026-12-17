namespace PaletteNudge.Tests;

public class NativeMethodsTests
{
    [Fact]
    public void 키마다_누름과_뗌을_순서대로_만든다()
    {
        var inputs = NativeMethods.CreateKeyInputs([0x31, 0xBC]);

        Assert.Equal([(0x31, 0u), (0x31, 2u), (0xBC, 0u), (0xBC, 2u)], inputs.Select(input => ((int)input.VirtualKey, input.Flags)));
        Assert.All(inputs, input => Assert.NotEqual(0, input.ScanCode));
    }

    [Fact]
    public void 키_입력_구조체의_크기가_64비트_INPUT과_같다()
    {
        Assert.Equal(40, System.Runtime.InteropServices.Marshal.SizeOf<NativeMethods.KeyInput>());
    }

    [Fact]
    public void 프로세스의_실행_파일_경로를_읽는다()
    {
        Assert.Equal(Environment.ProcessPath, NativeMethods.GetProcessImagePath((uint)Environment.ProcessId), ignoreCase: true);
    }

    [Fact]
    public void 없는_프로세스면_null이다()
    {
        Assert.Null(NativeMethods.GetProcessImagePath(uint.MaxValue));
        Assert.Null(NativeMethods.GetIntegrityLevel(-1));
    }

    [Fact]
    public void 프로세스의_무결성_수준을_읽는다()
    {
        // 0x2000 일반 실행, 0x3000 관리자 권한, 0x4000 시스템
        Assert.InRange(NativeMethods.GetIntegrityLevel(Environment.ProcessId) ?? 0, 0x2000u, 0x4000u);
    }
}

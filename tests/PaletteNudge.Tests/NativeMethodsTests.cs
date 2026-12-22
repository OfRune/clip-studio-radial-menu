namespace PaletteNudge.Tests;

public class NativeMethodsTests
{
    [Fact]
    public void 키마다_누름과_뗌을_순서대로_만든다()
    {
        var inputs = NativeMethods.CreateKeyInputs([0x31, 0xBC], []);

        Assert.Equal([(0x31, 0u), (0x31, 2u), (0xBC, 0u), (0xBC, 2u)], inputs.Select(input => ((int)input.VirtualKey, input.Flags)));
        Assert.All(inputs, input => Assert.NotEqual(0, input.ScanCode));
    }

    [Fact]
    public void 수정키는_키를_보내는_동안_누르고_있다가_반대_순서로_뗀다()
    {
        var inputs = NativeMethods.CreateKeyInputs([0x7C], [0x11, 0x10]);

        Assert.Equal(
            [(0x11, 0u), (0x10, 0u), (0x7C, 0u), (0x7C, 2u), (0x10, 2u), (0x11, 2u)],
            inputs.Select(input => ((int)input.VirtualKey, input.Flags)));
    }

    [Fact]
    public void 매크로의_단계는_단계마다_수정키를_누르고_떼며_차례로_잇는다()
    {
        var inputs = NativeMethods.CreateKeyInputs([([0x41], [0x11]), ([0x43], [0x10])]);

        Assert.Equal(
            [(0x11, 0u), (0x41, 0u), (0x41, 2u), (0x11, 2u), (0x10, 0u), (0x43, 0u), (0x43, 2u), (0x10, 2u)],
            inputs.Select(input => ((int)input.VirtualKey, input.Flags)));
    }

    [Fact]
    public void 방향키와_Delete는_키패드의_키와_구분해서_보낸다()
    {
        var inputs = NativeMethods.CreateKeyInputs([0x25, 0x2E], []);

        Assert.Equal([1u, 3u, 1u, 3u], inputs.Select(input => input.Flags));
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
    public void 키를_등록하고_풀_수_있고_이미_등록된_키는_오류를_돌려준다()
    {
        // 실제 키보드에 거의 없는 F24를 창 없이 이 스레드에 등록한다
        const int f24 = 0x87;
        Assert.Null(NativeMethods.RegisterKey(0, 1, f24));
        try
        {
            Assert.NotNull(NativeMethods.RegisterKey(0, 2, f24));
        }
        finally
        {
            Assert.True(NativeMethods.UnregisterKey(0, 1));
        }
    }

    [Fact]
    public void 프로세스의_무결성_수준을_읽는다()
    {
        // 0x2000 일반 실행, 0x3000 관리자 권한, 0x4000 시스템
        Assert.InRange(NativeMethods.GetIntegrityLevel(Environment.ProcessId) ?? 0, 0x2000u, 0x4000u);
    }
}

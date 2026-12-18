using PaletteNudge.Relay;
using PaletteNudge.Slots;

namespace PaletteNudge.Tests.Slots;

public class KeyCombinationTests
{
    [Theory]
    [InlineData("Ctrl+F13", 0x7C, "Ctrl+F13")]
    [InlineData(" alt + shift+ctrl + z ", 'Z', "Ctrl+Shift+Alt+Z")]
    [InlineData("f5", 0x74, "F5")]
    [InlineData("z", 'Z', "Z")]
    [InlineData("Ctrl+Z", 'Z', "Ctrl+Z")]
    [InlineData("Ctrl+0", '0', "Ctrl+0")]
    [InlineData("Shift+delete", 0x2E, "Shift+Delete")]
    [InlineData("left", 0x25, "Left")]
    [InlineData("Ctrl+num 1", 0x61, "Ctrl+NUM 1")]
    [InlineData("num *", 0x6A, "NUM *")]
    public void 글자로_적은_조합을_읽고_같은_모양으로_적는다(string text, int key, string expected)
    {
        var keys = KeyCombination.Parse(text, out var problem);

        Assert.Equal((key, expected, ""), (keys!.VirtualKey, keys.Text, problem));
        Assert.Equal(keys, KeyCombination.Parse(keys.Text, out _));
    }

    [Theory]
    [InlineData("왼쪽", 0x25, "Left")]
    [InlineData("Shift+오른쪽", 0x27, "Shift+Right")]
    [InlineData("위", 0x26, "Up")]
    [InlineData("아래", 0x28, "Down")]
    [InlineData("Ctrl+키패드 1", 0x61, "Ctrl+NUM 1")]
    [InlineData("키패드 0", 0x60, "NUM 0")]
    [InlineData("키패드 /", 0x6F, "NUM /")]
    public void 전에_저장한_키_이름도_읽고_새_이름으로_적는다(string text, int key, string expected)
    {
        var keys = KeyCombination.Parse(text, out var problem);

        Assert.Equal((key, expected, ""), (keys!.VirtualKey, keys.Text, problem));
    }

    [Theory]
    [InlineData("", "마지막에 키")]
    [InlineData(" ", "마지막에 키")]
    [InlineData("+", "마지막에 키")]
    [InlineData("Ctrl+", "마지막에 키")]
    [InlineData("Win+A", "Ctrl, Shift, Alt만")]
    [InlineData("A+B", "Ctrl, Shift, Alt만")]
    [InlineData("Ctrl+ctrl+A", "두 번")]
    [InlineData("Ctrl", "알 수 없는 키")]
    [InlineData("Ctrl+F25", "알 수 없는 키")]
    [InlineData("CapsLock", "알 수 없는 키")]
    [InlineData("한/영", "알 수 없는 키")]
    public void 형식이_맞지_않으면_이유를_알린다(string text, string reason)
    {
        Assert.Null(KeyCombination.Parse(text, out var problem));
        Assert.Contains(reason, problem);
    }

    [Fact]
    public void 수정키를_누른_채_키_하나를_보내는_순서를_만든다()
    {
        var keys = new KeyCombination(Ctrl: true, Shift: false, Alt: true, 0x7C).ToSequence();

        Assert.Equal([KeySequence.Ctrl, KeySequence.Alt], keys.Modifiers);
        Assert.Equal([0x7C], keys.VirtualKeys);
        Assert.Equal("Ctrl+Alt+F13", keys.Name);
    }
}

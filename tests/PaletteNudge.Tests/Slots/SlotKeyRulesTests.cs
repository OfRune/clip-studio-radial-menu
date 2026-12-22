using PaletteNudge.Slots;

namespace PaletteNudge.Tests.Slots;

public class SlotKeyRulesTests
{
    private const string TypingNotice = "CSP가 활성인 동안 이 키로 글자나 숫자를 입력할 수 없습니다";

    [Theory]
    [InlineData(0x70, "F1")]
    [InlineData(0x74, "F5")]
    [InlineData(0x77, "F8")]
    [InlineData(0x24, "Home")]
    [InlineData(0x2D, "Insert")]
    public void 거부_키가_아니면_안내_없이_쓸_수_있다(int key, string name)
    {
        Assert.Null(SlotKeyRules.FindProblem(key));
        Assert.Equal("", SlotKeyRules.Describe(key));
        Assert.Equal(name, SlotKeyRules.NameOf(key));
    }

    [Theory]
    [InlineData('1', "1", TypingNotice)]
    [InlineData('Q', "Q", TypingNotice)]
    [InlineData(0x61, "NUM 1", "NumLock을 켜야 합니다")]
    [InlineData(0x6E, "NUM .", "NumLock을 켜야 합니다")]
    [InlineData(0x6B, "NUM +", "")]
    public void 글자_키와_키패드_숫자_키는_안내하고_쓸_수_있다(int key, string name, string notice)
    {
        Assert.Null(SlotKeyRules.FindProblem(key));
        Assert.Equal(notice, SlotKeyRules.Describe(key));
        Assert.Equal(name, SlotKeyRules.NameOf(key));
    }

    [Fact]
    public void 기호_키는_글자_키로_보고_키보드_배열의_글자로_보인다()
    {
        Assert.Null(SlotKeyRules.FindProblem(0xBA));
        Assert.Equal(TypingNotice, SlotKeyRules.Describe(0xBA));
        Assert.DoesNotContain("0x", SlotKeyRules.NameOf(0xBA));
    }

    [Theory]
    [InlineData("기준 키", 0x78, 0x79, 0x7A, 0x7B)]
    [InlineData("F10", 0x79)]
    [InlineData("F12", 0x7B)]
    [InlineData("F13~F24", 0x7C, 0x87)]
    [InlineData("서브툴", 0xBC, 0xBE)]
    [InlineData("Ctrl", 0x10, 0x11, 0x12, 0x5B, 0x5C, 0xA0, 0xA5)]
    [InlineData("Esc", 0x08, 0x09, 0x0D, 0x1B, 0x20, 0x2E)]
    [InlineData("방향키", 0x25, 0x26, 0x27, 0x28)]
    [InlineData("알 수 없는", 0, 1, 2, 4, 0xFF, 0x1000)]
    public void 거부_키는_이유를_알린다(string reason, params int[] keys) =>
        Assert.All(keys, key => Assert.Contains(reason, SlotKeyRules.FindProblem(key)));
}

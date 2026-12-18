using PaletteNudge.Slots;

namespace PaletteNudge.Tests.Slots;

public class ShortcutConflictCheckerTests
{
    // 29~35는 숫자 2~8의 값으로 추정만 했으므로, 그 키를 쓰는 도구가 있어도 비교하지 않는다
    private static readonly Dictionary<int, string> ToolKeys = new() { [16] = "펜", [28] = "DOT PEN", [5] = " ", [29] = "추정 2", [35] = "추정 8" };

    private static readonly Dictionary<string, string> MenuCommands = new(StringComparer.OrdinalIgnoreCase)
    {
        ["F2"] = "cut",
        ["NUM+"] = "viewzoomin",
        ["Q"] = "0123456789ABCDEF0123456789ABCDEF",
        ["W"] = "",
    };

    [Theory]
    [InlineData(0x71, "CSP의 메뉴 명령 \"cut\"과(와) 겹칩니다")]
    [InlineData(0x6B, "CSP의 메뉴 명령 \"viewzoomin\"과(와) 겹칩니다")]
    [InlineData('Q', "CSP의 자동 동작과(와) 겹칩니다")]
    [InlineData('W', "CSP의 알 수 없는 기능과(와) 겹칩니다")]
    [InlineData('P', "CSP의 \"펜\"과(와) 겹칩니다")]
    [InlineData('1', "CSP의 \"DOT PEN\"과(와) 겹칩니다")]
    [InlineData('E', "CSP의 알 수 없는 기능과(와) 겹칩니다")]
    public void 메뉴_명령이나_도구가_쓰는_키는_겹친다고_알린다(int key, string conflict)
    {
        Assert.Equal((conflict, ""), new ShortcutConflictChecker(ToolKeys, MenuCommands).Check(key));
    }

    [Theory]
    [InlineData('A', "")]
    [InlineData(0x74, "이 키는 CSP의 서브툴과 겹치는지 확인하지 못했습니다(확인 불가)")]
    [InlineData('2', "이 키는 CSP의 서브툴과 겹치는지 확인하지 못했습니다(확인 불가)")]
    [InlineData('5', "이 키는 CSP의 서브툴과 겹치는지 확인하지 못했습니다(확인 불가)")]
    [InlineData('8', "이 키는 CSP의 서브툴과 겹치는지 확인하지 못했습니다(확인 불가)")]
    [InlineData(0xBA, "CSP의 단축키와 겹치는지 확인하지 못했습니다(확인 불가)")]
    public void 겹치지_않으면_확인하지_못한_부분만_알린다(int key, string notice)
    {
        Assert.Equal((null, notice), new ShortcutConflictChecker(ToolKeys, MenuCommands).Check(key));
    }

    [Fact]
    public void 메뉴_단축키를_읽지_못하면_도구만_확인한다()
    {
        var checker = new ShortcutConflictChecker(ToolKeys, menuCommands: null);

        Assert.Equal((null, "CSP의 메뉴 단축키를 읽지 못해 메뉴와 겹치는지는 확인하지 못했습니다"), checker.Check('A'));
        Assert.Equal("CSP의 \"펜\"과(와) 겹칩니다", checker.Check('P').Conflict);
    }
}

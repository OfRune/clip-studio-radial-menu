using PaletteNudge.Slots;

namespace PaletteNudge.Tests.Slots;

public class ShortcutConflictCheckerTests
{
    private static readonly Dictionary<int, string> ToolKeys = new() { [16] = "펜", [28] = "DOT PEN", [5] = " ", [29] = "연필", [35] = "붓", [45] = "에어브러시" };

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
    [InlineData('2', "CSP의 \"연필\"과(와) 겹칩니다")]
    [InlineData('8', "CSP의 \"붓\"과(와) 겹칩니다")]
    [InlineData(0x78, "CSP의 \"에어브러시\"과(와) 겹칩니다")]
    public void 메뉴_명령이나_도구가_쓰는_키는_겹친다고_알린다(int key, string conflict)
    {
        Assert.Equal(($"{conflict}. 앱이 켜져 있는 동안 CSP에서 이 단축키는 쓸 수 없습니다", ""), new ShortcutConflictChecker(ToolKeys, MenuCommands).Check(key));
    }

    [Theory]
    [InlineData('A', "")]
    [InlineData('5', "")]
    [InlineData('0', "이 키는 CSP의 서브툴과 겹치는지 확인하지 못했습니다(확인 불가)")]
    [InlineData(0x74, "")]
    [InlineData(0xBA, "CSP의 단축키와 겹치는지 확인하지 못했습니다(확인 불가)")]
    public void 겹치지_않으면_확인하지_못한_부분만_알린다(int key, string notice)
    {
        var expected = notice == "" ? "" : $"{notice}. {ShortcutConflictChecker.CheckInCsp}";
        Assert.Equal((null, expected), new ShortcutConflictChecker(ToolKeys, MenuCommands).Check(key));
    }

    [Fact]
    public void 메뉴_단축키를_읽지_못하면_도구만_확인한다()
    {
        var checker = new ShortcutConflictChecker(ToolKeys, menuCommands: null);

        Assert.Equal((null, "CSP의 메뉴 단축키를 읽지 못해 메뉴와 겹치는지는 확인하지 못했습니다. CSP의 [파일] → [단축키 설정]에서 이 키를 쓰는지 확인해 주세요"), checker.Check('A'));
        Assert.StartsWith("CSP의 \"펜\"과(와) 겹칩니다", checker.Check('P').Conflict);
    }
}

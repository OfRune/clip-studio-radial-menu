using System.Windows.Forms;
using PaletteNudge.Shell;

namespace PaletteNudge.Tests.Shell;

/// <summary>트레이 메뉴(app-ui FR-020).</summary>
public class TrayHostTests
{
    [Fact]
    public void 메뉴에는_설정_열기와_종료만_있고_누르면_알린다()
    {
        var pressed = new List<string>();
        using var menu = TrayHost.CreateMenu(() => pressed.Add("열기"), () => pressed.Add("종료"));

        var items = menu.Items.OfType<ToolStripMenuItem>().ToList();
        Assert.Equal(["설정 열기", "종료"], items.Select(item => item.Text));
        items.ForEach(item => item.PerformClick());

        Assert.Equal(["열기", "종료"], pressed);
    }
}

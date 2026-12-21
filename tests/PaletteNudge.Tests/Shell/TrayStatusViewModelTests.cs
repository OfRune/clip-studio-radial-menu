using PaletteNudge.Shell;

namespace PaletteNudge.Tests.Shell;

public class TrayStatusViewModelTests
{
    [Fact]
    public void CSP를_찾는_동안과_활성_창이_아닌_동안은_대기다()
    {
        var status = new TrayStatusViewModel();
        Assert.Equal(TrayState.Waiting, status.State);

        status.SetCspActive(true);
        Assert.Equal(TrayState.Waiting, status.State);

        status.SetCspFound(true);
        status.SetCspActive(false);
        Assert.Equal(TrayState.Waiting, status.State);
        Assert.Contains("기다리는 중", status.Text);
    }

    [Fact]
    public void CSP를_찾았고_활성_창이면_정상이다()
    {
        var status = new TrayStatusViewModel();

        status.SetCspFound(true);
        status.SetCspActive(true);

        Assert.Equal(TrayState.Normal, status.State);
        Assert.Contains("연결됨", status.Text);
    }

    [Fact]
    public void CSP를_찾지_못했거나_키를_보낼_수_없으면_주의다()
    {
        var status = new TrayStatusViewModel();
        status.SetCspActive(true);

        status.SetCspFound(false);
        Assert.Equal(TrayState.Caution, status.State);

        status.SetCspFound(true);
        status.SetKeysBlocked(true);
        Assert.Equal(TrayState.Caution, status.State);
        Assert.Contains("찾지 못했거나", status.Text);

        status.SetKeysBlocked(false);
        Assert.Equal(TrayState.Normal, status.State);
    }

    [Fact]
    public void 상태가_바뀔_때만_알린다()
    {
        var status = new TrayStatusViewModel();
        var changed = 0;
        status.Changed += (_, _) => changed++;

        status.SetCspFound(true);
        status.SetCspFound(true);
        status.SetCspActive(true);
        status.SetCspActive(true);

        Assert.Equal(1, changed);
    }

    [Fact]
    public void 세_상태의_아이콘과_문구가_서로_다르다()
    {
        var status = new TrayStatusViewModel();
        var seen = new List<(System.Drawing.Icon Icon, string Text)> { (status.Icon, status.Text) };
        status.SetCspFound(true);
        status.SetCspActive(true);
        seen.Add((status.Icon, status.Text));
        status.SetCspFound(false);
        seen.Add((status.Icon, status.Text));

        Assert.Equal(3, seen.Select(item => item.Icon).Distinct().Count());
        Assert.Equal(3, seen.Select(item => item.Text).Distinct().Count());
        // 트레이 아이콘 문구는 127자를 넘으면 Windows Forms가 받지 않는다
        Assert.All(seen, item => Assert.InRange(item.Text.Length, 1, 127));
    }
}

using System.IO;
using System.Windows;
using PaletteNudge.Notify;

namespace PaletteNudge.Tests.Notify;

public sealed class NoticeServiceTests
{
    private readonly List<(string Text, string Caption, MessageBoxButton Buttons)> _shown = [];
    private DateTime _now = new(2026, 12, 19, 0, 0, 0, DateTimeKind.Utc);
    private MessageBoxResult _answer = MessageBoxResult.OK;
    private Action? _whileOpen;

    private NoticeService CreateService() => new(
        (_, text, caption, buttons, _) =>
        {
            _shown.Add((text, caption, buttons));
            _whileOpen?.Invoke();
            return _answer;
        },
        () => _now);

    [Fact]
    public void 같은_오류는_닫은_뒤_잠깐_동안_다시_띄우지_않는다()
    {
        var notices = CreateService();

        Assert.True(notices.Alert(null, "폴더를 열지 못했습니다"));
        _now += NoticeService.RepeatWindow - TimeSpan.FromSeconds(1);
        Assert.False(notices.Alert(null, "폴더를 열지 못했습니다"));
        Assert.True(notices.Alert(null, "다른 오류"));
        _now += TimeSpan.FromSeconds(1);
        Assert.True(notices.Alert(null, "폴더를 열지 못했습니다"));

        Assert.Equal(["폴더를 열지 못했습니다", "다른 오류", "폴더를 열지 못했습니다"], _shown.Select(item => item.Text));

        // 시간이 지난 오류는 기억하지 않는다
        _now += NoticeService.RepeatWindow;
        notices.Alert(null, "새 오류");
        Assert.Equal(1, notices.RememberedCount);
        Assert.All(_shown, item => Assert.Equal((MessageBoxButton.OK, "PaletteNudge"), (item.Buttons, item.Caption)));
    }

    [Fact]
    public void 오류_팝업이_떠_있는_동안_같은_오류가_다시_와도_하나만_뜬다()
    {
        var notices = CreateService();
        var again = true;
        _whileOpen = () => again = notices.Alert(null, "같은 오류");

        Assert.True(notices.Alert(null, "같은 오류"));

        Assert.False(again);
        Assert.Single(_shown);
    }

    [Fact]
    public void 확인은_예를_눌렀을_때만_진행하고_떠_있는_동안_겹쳐_뜨지_않는다()
    {
        var notices = CreateService();
        var again = true;
        _whileOpen = () => again = notices.Confirm(null, "프리셋을 지울까요?");
        _answer = MessageBoxResult.Yes;

        Assert.True(notices.Confirm(null, "프리셋을 지울까요?"));
        Assert.False(again);

        _whileOpen = null;
        _answer = MessageBoxResult.No;
        Assert.False(notices.Confirm(null, "프리셋을 지울까요?"));

        // 확인은 사용자가 직접 한 동작이라 방금 닫았어도 다시 묻는다
        Assert.Equal(2, _shown.Count);
        Assert.All(_shown, item => Assert.Equal(MessageBoxButton.YesNo, item.Buttons));
    }

    [Fact]
    public void 팝업은_NoticeService에서만_띄운다()
    {
        var source = FindSourceFolder();
        var found = Directory.EnumerateFiles(source, "*.cs", SearchOption.AllDirectories)
            .Where(path => !path.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")
                && Path.GetFileName(path) != "NoticeService.cs"
                && File.ReadAllText(path).Contains("MessageBox.Show"))
            .Select(path => Path.GetRelativePath(source, path));

        Assert.Empty(found);
    }

    private static string FindSourceFolder()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            var source = Path.Combine(folder.FullName, "src", "PaletteNudge");
            if (Directory.Exists(source))
            {
                return source;
            }
        }

        throw new DirectoryNotFoundException("src/PaletteNudge를 찾지 못했습니다");
    }
}

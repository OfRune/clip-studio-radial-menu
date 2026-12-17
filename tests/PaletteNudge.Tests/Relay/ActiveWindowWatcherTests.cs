using PaletteNudge.Relay;

namespace PaletteNudge.Tests.Relay;

public class ActiveWindowWatcherTests
{
    [Fact]
    public void 활성_상태가_바뀔_때만_알린다()
    {
        var isActive = false;
        var changes = new List<bool>();
        var watcher = new ActiveWindowWatcher(() => isActive);
        watcher.Changed += changes.Add;

        watcher.Check();
        isActive = true;
        watcher.Check();
        watcher.Check();
        isActive = false;
        watcher.Check();

        Assert.Equal([true, false], changes);
    }
}

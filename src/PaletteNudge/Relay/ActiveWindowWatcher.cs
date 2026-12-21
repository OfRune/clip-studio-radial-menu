using System.Windows.Threading;

namespace PaletteNudge.Relay;

/// <summary>CSP가 활성 창인지 짧은 간격으로 확인하고 바뀌면 알린다(FR-005). 후킹은 쓰지 않는다.</summary>
internal sealed class ActiveWindowWatcher(Func<bool> isCspActive)
{
    private static readonly TimeSpan Interval = TimeSpan.FromMilliseconds(50);

    private readonly DispatcherTimer _timer = new(DispatcherPriority.Normal) { Interval = Interval };
    private bool _isActive;
    private bool _isStarted;

    /// <summary>CSP가 활성 창이 되었으면 true, 아니게 되었으면 false.</summary>
    public event Action<bool>? Changed;

    /// <summary>이미 시작했으면 아무것도 하지 않는다.</summary>
    public void Start()
    {
        if (_isStarted)
        {
            return;
        }

        _isStarted = true;
        _timer.Tick += (_, _) => Check();
        _timer.Start();
    }

    public void Stop() => _timer.Stop();

    internal void Check()
    {
        var isActive = isCspActive();
        if (isActive != _isActive)
        {
            _isActive = isActive;
            Changed?.Invoke(isActive);
        }
    }
}

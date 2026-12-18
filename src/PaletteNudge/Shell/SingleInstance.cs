namespace PaletteNudge.Shell;

/// <summary>
/// 앱을 한 번에 하나만 실행한다(FR-032). 이름 있는 뮤텍스를 먼저 잡은 실행이 앱이 되고,
/// 뒤에 실행된 쪽은 이름 있는 이벤트로 앞의 앱에 설정 창을 보여 달라고 알린 뒤 끝난다.
/// 만든 스레드에서 <see cref="Dispose"/>해야 뮤텍스를 놓을 수 있다.
/// </summary>
internal sealed class SingleInstance : IDisposable
{
    private readonly Mutex _mutex;
    private readonly EventWaitHandle _showRequest;
    private RegisteredWaitHandle? _listener;

    /// <param name="name">같은 앱끼리 같은 이름을 쓴다. 테스트는 다른 이름을 쓴다.</param>
    public SingleInstance(string name)
    {
        _mutex = new Mutex(initiallyOwned: false, $@"Local\{name}.Instance");
        try
        {
            IsFirst = _mutex.WaitOne(TimeSpan.Zero);
        }
        catch (AbandonedMutexException)
        {
            // 앞의 앱이 비정상으로 끝나 놓지 못한 뮤텍스는 이 실행이 넘겨받는다
            IsFirst = true;
        }

        // 자동으로 되돌아가는 이벤트라, 앱이 듣기 전에 온 요청도 한 번은 받는다
        _showRequest = new EventWaitHandle(false, EventResetMode.AutoReset, $@"Local\{name}.Show");
    }

    /// <summary>이 실행이 앱이 되었다. false이면 이미 실행 중인 앱이 있다.</summary>
    public bool IsFirst { get; }

    /// <summary>현재 사용자의 앱 이름. 같은 로그인 세션 안에서만 하나로 막는다.</summary>
    public static SingleInstance ForCurrentUser() => new("PaletteNudge");

    /// <summary>뒤에 실행된 쪽의 요청을 받을 때마다 부른다. 스레드 풀에서 부르므로 화면은 받는 쪽이 화면 스레드로 넘긴다.</summary>
    public void Listen(Action onShowRequested)
    {
        if (!IsFirst || _listener is not null)
        {
            throw new InvalidOperationException("앱이 된 실행에서 한 번만 들을 수 있습니다");
        }

        _listener = ThreadPool.RegisterWaitForSingleObject(
            _showRequest, (_, _) => onShowRequested(), null, Timeout.Infinite, executeOnlyOnce: false);
    }

    /// <summary>이미 실행 중인 앱에 설정 창을 앞으로 가져오라고 알린다. 사용자가 방금 실행한 이 프로세스가 앞으로 가져올 권한을 넘긴다.</summary>
    public void RequestShow()
    {
        NativeMethods.AllowAnyForegroundWindow();
        _showRequest.Set();
    }

    public void Dispose()
    {
        _listener?.Unregister(null);
        if (IsFirst)
        {
            _mutex.ReleaseMutex();
        }

        _mutex.Dispose();
        _showRequest.Dispose();
    }
}

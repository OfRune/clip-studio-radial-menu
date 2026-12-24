using PaletteNudge.Shell;

namespace PaletteNudge.Tests.Shell;

public sealed class SingleInstanceTests
{
    // 실제 앱이나 다른 테스트와 겹치지 않게 테스트마다 이름을 새로 만든다
    private readonly string _name = $"PaletteNudge.Test.{Guid.NewGuid():N}";

    [Fact]
    public void 먼저_실행한_쪽만_앱이_되고_끝나면_다음_실행이_앱이_된다()
    {
        using (var first = new SingleInstance(_name))
        {
            Assert.True(first.IsFirst);
            Assert.False(OnOtherThread(() =>
            {
                using var second = new SingleInstance(_name);
                return second.IsFirst;
            }));
        }

        Assert.True(OnOtherThread(() =>
        {
            using var next = new SingleInstance(_name);
            return next.IsFirst;
        }));
    }

    [Fact]
    public void 뒤에_실행한_쪽의_요청을_앞의_앱이_받는다()
    {
        using var first = new SingleInstance(_name);
        using var received = new SemaphoreSlim(0);
        first.Listen(() => received.Release());

        OnOtherThread(() =>
        {
            using var second = new SingleInstance(_name);
            second.RequestShow();
            return true;
        });
        Assert.True(received.Wait(TimeSpan.FromSeconds(30)));

        // 두 번째 요청도 받는다
        OnOtherThread(() =>
        {
            using var third = new SingleInstance(_name);
            third.RequestShow();
            return true;
        });
        Assert.True(received.Wait(TimeSpan.FromSeconds(30)));
    }

    [Fact]
    public void 앱이_듣기_전에_온_요청도_한_번_받는다()
    {
        using var first = new SingleInstance(_name);
        OnOtherThread(() =>
        {
            using var second = new SingleInstance(_name);
            second.RequestShow();
            return true;
        });

        using var received = new SemaphoreSlim(0);
        first.Listen(() => received.Release());

        Assert.True(received.Wait(TimeSpan.FromSeconds(30)));
        Assert.False(received.Wait(TimeSpan.FromMilliseconds(200)));
    }

    [Fact]
    public void 앞의_앱이_놓지_못하고_끝난_뮤텍스는_다음_실행이_넘겨받는다()
    {
        // 뮤텍스를 잡은 스레드가 놓지 않고 끝나면 Windows가 버려진 뮤텍스로 표시한다
        OnOtherThread(() =>
        {
            var crashed = new Mutex(false, $@"Local\{_name}.Instance");
            return crashed.WaitOne(TimeSpan.Zero);
        });

        // Join은 OS 스레드가 완전히 끝나기 전에 돌아올 수 있어, 버려진 표시가 생길 때까지 잠깐 다시 시도한다
        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(30);
        var next = new SingleInstance(_name);
        while (!next.IsFirst && DateTime.UtcNow < deadline)
        {
            next.Dispose();
            Thread.Sleep(10);
            next = new SingleInstance(_name);
        }

        using (next)
        {
            Assert.True(next.IsFirst);
        }
    }

    [Fact]
    public void 앱이_아닌_실행은_요청을_들을_수_없다()
    {
        using var first = new SingleInstance(_name);
        OnOtherThread(() =>
        {
            using var second = new SingleInstance(_name);
            Assert.Throws<InvalidOperationException>(() => second.Listen(() => { }));
            return true;
        });
    }

    // 뮤텍스는 잡은 스레드가 다시 잡을 수 있어서, 다른 실행은 다른 스레드로 흉내 낸다
    private static bool OnOtherThread(Func<bool> action)
    {
        var result = false;
        Exception? error = null;
        var thread = new Thread(() => error = Record.Exception(() => result = action()));
        thread.Start();
        thread.Join();
        if (error is not null)
        {
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Throw(error);
        }

        return result;
    }
}

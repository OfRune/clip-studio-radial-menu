using PaletteNudge.Logging;
using PaletteNudge.Relay;
using PaletteNudge.Strings;

namespace PaletteNudge.QuickSlot;

/// <summary>
/// 화면의 한 점의 색을 CSP의 그리기색으로 만든다(ui-ux FR-050). CSP의 화면색 추출 단축키를 보내고 그 점을 한 번 클릭하면
/// CSP가 그 픽셀의 색을 가져가고 쓰던 도구로 돌아온다.
/// </summary>
/// <param name="findKeys">화면색 추출 단축키와, 보낼 수 없으면 그 이유.</param>
/// <param name="send">키 순서를 보낸다. 두 번째 값은 로그에 남길 요청한 곳이다.</param>
/// <param name="click">화면 좌표(물리 픽셀)를 왼쪽 클릭한다. 모두 받아들였으면 null, 아니면 Windows 오류 코드를 돌려준다.</param>
internal sealed class ColorPickService(
    Func<(KeySequence? Keys, string Problem)> findKeys,
    QuickSlotProbes probes,
    Func<KeySequence, string, Task<SendResult>> send,
    Func<(int X, int Y), int?> click,
    Func<TimeSpan, Task> delay,
    ILog log)
{
    /// <summary>기능 DB에서 화면색 추출의 ID.</summary>
    public const string FeatureId = "F0076";

    /// <summary>단축키를 받은 CSP가 색을 가져갈 준비를 하는 시간(csp-findings 12절).</summary>
    public static readonly TimeSpan ClickDelay = TimeSpan.FromMilliseconds(50);

    private const string Source = "quickSlotColor";

    /// <param name="point">색을 가져갈 화면 좌표(물리 픽셀).</param>
    /// <param name="isOpen">색을 고른 원이 아직 열려 있는지.</param>
    /// <returns>사용자에게 보일 이유. 보냈거나 보일 것이 없으면 빈 문자열.</returns>
    public async Task<string> PickAsync((int X, int Y) point, Func<bool> isOpen)
    {
        var (keys, problem) = findKeys();
        if (keys is null)
        {
            LogSkip(problem);
            return problem == Ui.Get("feature.problem.noKey")
                ? Ui.Get("quickSlot.colorNoKey")
                : Ui.Format("quickSlot.colorProblem", problem);
        }

        if (probes.IsModifierDown)
        {
            LogSkip("수정키가 눌려 있음");
            return "";
        }

        await WaitForButtonAsync();
        if (probes.IsMouseButtonDown())
        {
            LogSkip("마우스 버튼이 눌려 있음");
            return "";
        }

        if (!isOpen())
        {
            LogSkip("원이 닫힘");
            return "";
        }

        if (await send(keys, Source) != SendResult.Sent)
        {
            return "";
        }

        await delay(ClickDelay);
        if (!isOpen())
        {
            LogSkip("원이 닫힘");
            return "";
        }

        if (!probes.IsCspActive())
        {
            LogSkip("CSP가 활성 창이 아님");
            return "";
        }

        if (click(point) is { } errorCode)
        {
            log.Write("error", new { call = "SendInput", code = errorCode, source = Source });
            return "";
        }

        log.Write("quickSlot", new { state = "color" });
        return "";
    }

    /// <summary>펜을 뗀 것이 버튼 상태에 늦게 나타날 수 있어 잠깐 기다린다.</summary>
    private async Task WaitForButtonAsync()
    {
        for (var waited = TimeSpan.Zero;
            probes.IsMouseButtonDown() && waited < QuickSlotService.ButtonReleaseWait;
            waited += QuickSlotService.CheckInterval)
        {
            await delay(QuickSlotService.CheckInterval);
        }
    }

    private void LogSkip(string reason) => log.Write("skip", new { source = Source, reason });
}

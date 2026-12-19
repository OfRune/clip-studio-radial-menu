using System.Windows;

namespace PaletteNudge.Notify;

/// <summary>
/// 팝업으로 알리는 방식을 한 곳에서 정한다(FR-025). 팝업은 이 클래스로만 띄운다.
/// 입력 오류와 안내는 팝업 대신 각 화면의 입력칸 바로 옆에 보인다.
/// </summary>
internal sealed class NoticeService
{
    /// <summary>같은 오류 팝업을 닫은 뒤 이 시간 안에 같은 오류가 다시 나면 띄우지 않는다.</summary>
    public static readonly TimeSpan RepeatWindow = TimeSpan.FromSeconds(10);

    private const string AppName = "PaletteNudge";

    private readonly Func<Window?, string, string, MessageBoxButton, MessageBoxImage, MessageBoxResult> _show;
    private readonly Func<DateTime> _now;
    private readonly HashSet<string> _open = [];
    private readonly Dictionary<string, DateTime> _closedAt = [];

    /// <summary>다시 띄우지 않고 기다리는 오류 수. 시험용.</summary>
    internal int RememberedCount => _closedAt.Count;

    /// <param name="show">팝업을 띄우고 누른 버튼을 돌려준다. 시험에서는 화면 없이 흉내 낸다.</param>
    /// <param name="now">지금 시각(UTC).</param>
    public NoticeService(
        Func<Window?, string, string, MessageBoxButton, MessageBoxImage, MessageBoxResult> show,
        Func<DateTime> now) => (_show, _now) = (show, now);

    public static NoticeService ForWindows() => new(
        (owner, text, caption, buttons, image) => owner is null
            ? MessageBox.Show(text, caption, buttons, image)
            : MessageBox.Show(owner, text, caption, buttons, image),
        () => DateTime.UtcNow);

    /// <summary>
    /// 되돌릴 수 없는 동작(덮어쓰기, 삭제, 설정 가져오기) 전에 사용자 확인을 받는다.
    /// 같은 확인이 이미 떠 있으면 하나 더 띄우지 않고 진행하지 않는다.
    /// </summary>
    /// <returns>사용자가 "예"를 눌렀으면 true.</returns>
    public bool Confirm(Window? owner, string message) =>
        Show(owner, message, MessageBoxButton.YesNo, MessageBoxImage.Warning) == MessageBoxResult.Yes;

    /// <summary>
    /// 알릴 입력칸이 없는 곳의 오류를 팝업으로 알린다. 같은 오류가 떠 있거나 닫은 지
    /// <see cref="RepeatWindow"/>가 지나지 않았으면 다시 띄우지 않는다.
    /// </summary>
    /// <returns>팝업을 띄웠으면 true.</returns>
    public bool Alert(Window? owner, string message)
    {
        // 문구에 경로나 오류 내용이 들어가 계속 바뀔 수 있어, 지난 기록은 지워 쌓이지 않게 한다
        foreach (var old in _closedAt.Where(item => _now() - item.Value >= RepeatWindow).Select(item => item.Key).ToList())
        {
            _closedAt.Remove(old);
        }

        if (_closedAt.ContainsKey(message))
        {
            return false;
        }

        var result = Show(owner, message, MessageBoxButton.OK, MessageBoxImage.Error);
        if (result is null)
        {
            return false;
        }

        _closedAt[message] = _now();
        return true;
    }

    /// <returns>같은 문구의 팝업이 이미 떠 있어 띄우지 않았으면 null.</returns>
    private MessageBoxResult? Show(Window? owner, string message, MessageBoxButton buttons, MessageBoxImage image)
    {
        // 팝업이 떠 있는 동안에도 메시지 처리가 돌아서 같은 요청이 다시 들어올 수 있다
        if (!_open.Add(message))
        {
            return null;
        }

        try
        {
            return _show(owner, message, owner?.Title ?? AppName, buttons, image);
        }
        finally
        {
            _open.Remove(message);
        }
    }
}

using System.ComponentModel;

namespace PaletteNudge.Csp;

/// <summary>상태 영역에 보이는 CSP 감지 결과.</summary>
internal sealed class CspStatusViewModel : INotifyPropertyChanged
{
    private CspInstall? _selected;
    private bool _searched;

    public event PropertyChangedEventHandler? PropertyChanged;

    public IReadOnlyList<CspInstall> Installs { get; private set; } = [];

    /// <summary>사용할 CSP. 여러 개를 찾았으면 사용자가 바꿀 수 있다.</summary>
    public CspInstall? Selected
    {
        get => _selected;
        set
        {
            _selected = value;
            NotifyAll();
        }
    }

    public bool HasChoice => Installs.Count > 1;

    public string PathText => (_searched, Selected) switch
    {
        (false, _) => "CSP를 찾는 중입니다",
        (_, null) => "CSP를 찾지 못했습니다",
        (_, { } install) => install.ExePath,
    };

    public string VersionText => Selected switch
    {
        null => "-",
        { Version: null } => "확인하지 못함",
        { Version: { } version } => version.ToString(),
    };

    public string WarningText => Selected is { IsVerifiedVersion: false } ? "지원이 확인되지 않은 버전입니다" : "";

    public void Show(IReadOnlyList<CspInstall> installs)
    {
        _searched = true;
        Installs = installs;
        Selected = installs.Count > 0 ? installs[0] : null;
    }

    // 이름이 비어 있으면 모든 속성이 바뀐 것으로 본다
    private void NotifyAll() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
}

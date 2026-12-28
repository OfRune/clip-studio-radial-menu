using System.ComponentModel;
using PaletteNudge.Strings;
using PaletteNudge.Tools;

namespace PaletteNudge.Setup;

/// <summary>CSP 연결 영역의 기준 키 상태 표. 도구 정보를 다시 읽을 때마다 새로 만든다(FR-028, FR-033).</summary>
internal sealed class BaseKeyStatusViewModel : INotifyPropertyChanged
{
    private readonly ToolCatalog _catalog;

    public BaseKeyStatusViewModel(ToolCatalog catalog)
    {
        _catalog = catalog;
        catalog.Changed += (_, _) => Update();
        Update();
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public IReadOnlyList<BaseKeyStatusRow> Rows { get; private set; } = [];

    /// <summary>기준 키가 있거나 필요한 그룹의 줄. 화면색 추출 단축키는 그룹이 아니라서 세지 않는다.</summary>
    private IReadOnlyList<BaseKeyStatusRow> _groups = [];

    public string EmptyText => _groups.Count == 0 ? Ui.Get("baseKeys.empty") : "";

    /// <summary>준비된 그룹의 수. 보일 그룹이 없으면 빈 문자열.</summary>
    public string SummaryText => _groups.Count == 0 ? "" : Ui.Format("baseKeys.summary", _groups.Count, _groups.Count(row => row.IsReady));

    private void Update()
    {
        _groups = BaseKeyStatusRow.CreateAll(_catalog.Result, _catalog.MenuKeys, _catalog.OverlappingAppKeys);
        Rows = _catalog.ColorKey is { } colorKey ? [.. _groups, BaseKeyStatusRow.Create(colorKey)] : _groups;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
    }
}

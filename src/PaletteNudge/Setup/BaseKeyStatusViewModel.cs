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

    public string EmptyText => Rows.Count == 0 ? Ui.Get("baseKeys.empty") : "";

    /// <summary>준비된 그룹의 수. 보일 그룹이 없으면 빈 문자열.</summary>
    public string SummaryText => Rows.Count == 0 ? "" : Ui.Format("baseKeys.summary", Rows.Count, Rows.Count(row => row.IsReady));

    private void Update()
    {
        Rows = BaseKeyStatusRow.CreateAll(_catalog.Result, _catalog.MenuKeys);
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
    }
}

using System.ComponentModel;
using PaletteNudge.Strings;

namespace PaletteNudge.Tools;

/// <summary>도구 영역에 보이는 목록과 읽기 상태.</summary>
internal sealed class ToolListViewModel : INotifyPropertyChanged
{
    private readonly ToolCatalog _catalog;
    private ToolReadResult _shown = ToolReadResult.Empty;
    private List<ToolTreeItem> _all = [];
    private string _searchText = "";

    public ToolListViewModel(ToolCatalog catalog)
    {
        _catalog = catalog;
        catalog.Changed += (_, _) => Update();
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public IReadOnlyList<ToolTreeItem> Tools { get; private set; } = [];

    /// <summary>찾을 서브툴 이름. 비우면 모두 보인다.</summary>
    public string SearchText
    {
        get => _searchText;
        set
        {
            _searchText = value;
            Search();
            NotifyAll();
        }
    }

    public string SearchResultText => _all.Count > 0 && Tools.Count == 0 ? Ui.Get("tools.noMatch") : "";

    public bool CanReload => !_catalog.IsReading;

    public string ErrorText => _catalog switch
    {
        { HasFailed: false, LastReadAt: not null, MenuKeys: null } =>
            Ui.Get("tools.menuNotRead"),
        { HasFailed: false } => "",
        { Tools.Count: 0 } => Ui.Get("tools.notRead"),
        _ => Ui.Get("tools.notReadKeepList"),
    };

    public string LastReadText => _catalog.LastReadAt is { } time ? Ui.Format("tools.lastRead", time) : Ui.Get("tools.neverRead");

    private void Update()
    {
        // 목록을 새로 만들면 펼친 항목이 접히므로, 읽는 중이거나 실패했을 때는 그대로 둔다
        if (!ReferenceEquals(_shown, _catalog.Result))
        {
            _shown = _catalog.Result;
            _all = ToolTreeItem.CreateAll(_shown, _catalog.MenuKeys);
            Search();
        }

        NotifyAll();
    }

    private void Search() => Tools = _searchText.Trim() is { Length: > 0 } text ? ToolTreeItem.Filter(_all, text) : _all;

    // 이름이 비어 있으면 모든 속성이 바뀐 것으로 본다
    private void NotifyAll() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
}

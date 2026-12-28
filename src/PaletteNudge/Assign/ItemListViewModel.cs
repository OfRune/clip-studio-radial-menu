using System.ComponentModel;
using PaletteNudge.Features;
using PaletteNudge.Slots;
using PaletteNudge.Strings;
using PaletteNudge.Tools;

namespace PaletteNudge.Assign;

/// <summary>항목 목록의 한 줄. 도구, 그룹, 서브툴, 기능이거나 이들을 묶는 줄(새로 추가됨, 기능 묶음)이다.</summary>
/// <param name="Key">목록을 다시 만들어도 같은 줄을 찾는 값.</param>
/// <param name="Level">들여쓰기 단계.</param>
/// <param name="CanLink">지금 칸에 연결할 수 있는지. 묶는 줄은 연결 대상이 아니지만 흐리게 보이지 않도록 true다.</param>
/// <param name="IsHeader">아래 줄을 묶는 줄(도구, 그룹, 새로 추가됨, 기능 묶음)인지.</param>
internal sealed record ItemRow(string Key, int Level, string Name, string Detail, bool CanLink, bool IsHeader = false)
{
    public ToolTreeItem? Tool { get; init; }

    public FeatureRow? Feature { get; init; }

    /// <summary>"그룹째 넣기"를 보일 줄인지.</summary>
    public bool IsGroup => Tool?.Switch?.Kind == SwitchKind.Group;

    public string FillName => Ui.Format("items.fillName", Name);

    /// <summary>칸에 연결할 수 있는 종류의 줄인지. 묶기만 하는 줄은 아니다.</summary>
    public bool IsItem => Tool is not null || Feature is not null;

    public double Indent => Level * 16;

    /// <summary>화면 읽기 프로그램에 알릴 이름.</summary>
    public string FullText => Detail == "" ? Name : $"{Name}, {Detail}";

    /// <summary>줄에 보이는 내용이 같은지. 같으면 목록을 바꾸지 않아 고른 줄과 스크롤 위치가 남는다.</summary>
    public bool LooksLike(ItemRow other) => this with { Tool = null, Feature = null } == other with { Tool = null, Feature = null };
}

/// <summary>
/// 슬롯 할당 화면의 항목 목록(ui-ux FR-042). 도구 › 그룹 › 서브툴, 기능과 매크로를 한 목록에 보이고 검색 칸 하나로 찾는다.
/// </summary>
internal sealed class ItemListViewModel : INotifyPropertyChanged
{
    private readonly SlotListViewModel _slots;
    private readonly ToolListViewModel _tools;
    private readonly FeatureListViewModel _features;
    private string _searchText = "";
    private bool _isSearching;
    private bool _isReplacing;
    private string? _selectedKey;

    public ItemListViewModel(SlotListViewModel slots, ToolListViewModel tools, FeatureListViewModel features)
    {
        (_slots, _tools, _features) = (slots, tools, features);
        // 바로 실행 키나 도구 정보가 바뀌면 연결할 수 있는 항목도 바뀐다
        slots.PropertyChanged += (_, _) => Update();
        tools.PropertyChanged += (_, _) => Update();
        features.PropertyChanged += (_, _) => Update();
        Update();
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public IReadOnlyList<ItemRow> Rows { get; private set; } = [];

    public string SearchText
    {
        get => _searchText;
        set
        {
            _searchText = value;
            _isSearching = true;
            _tools.SearchText = value;
            _features.SearchText = value;
            _isSearching = false;
            Update();
        }
    }

    /// <summary>고른 줄. 연결은 누르거나 Enter를 눌러야 하고, 고르는 것만으로는 하지 않는다.</summary>
    public ItemRow? SelectedRow
    {
        get => _isReplacing ? null : Rows.FirstOrDefault(row => row.Key == _selectedKey);
        set
        {
            // 목록을 바꾸는 동안 화면이 null을 넣는다. 같은 줄이 새 목록에 있으면 다시 고르도록 무시한다
            if (value is not null)
            {
                _selectedKey = value.Key;
            }
        }
    }

    public string NoMatchText => Rows.Count == 0 && _searchText.Trim() != "" ? Ui.Get("items.noMatch") : "";

    /// <summary>앞서 읽은 도구 목록이나 CSP 기본 단축키를 쓰고 있다는 안내. 없으면 빈 문자열.</summary>
    public string NoticeText => string.Join(" ", new[] { _slots.ToolsNoticeText == "" ? _tools.ErrorText : "", _features.NoticeText }.Where(text => text != ""));

    /// <summary>그룹 줄의 서브툴 모두. 검색 중이어도 거르지 않는다.</summary>
    public IReadOnlyList<ToolTreeItem> SubToolsOf(ItemRow row) => row is { IsGroup: true, Tool.Switch: { } group } ? _tools.SubToolsOf(group) : [];

    private void Update()
    {
        if (_isSearching)
        {
            return;
        }

        var rows = NewRows().Concat(ToolRows()).Concat(FeatureRows()).ToList();
        // 목록을 바꾸면 화면의 고른 줄이 풀리고, 바꾸는 도중에 다시 고르면 화면이 무시한다. 새 목록이 들어간 뒤에 고르게 한다
        _isReplacing = rows.Count != Rows.Count || !rows.Zip(Rows).All(pair => pair.First.LooksLike(pair.Second));
        if (_isReplacing)
        {
            Rows = rows;
        }

        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
        if (_isReplacing)
        {
            _isReplacing = false;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(SelectedRow)));
        }
    }

    /// <summary>"새로 추가됨" 묶음. 같은 서브툴이 원래 그룹에도 있으므로 줄을 찾는 값을 따로 둔다.</summary>
    private IEnumerable<ItemRow> NewRows()
    {
        var items = _tools.NewSubTools.ToList();
        return items.Count == 0
            ? []
            : items
                .Select(item => new ItemRow($"new:{item.SubToolUuid}", 1, item.Name, item.Detail, _slots.CanLink(item)) { Tool = item })
                .Prepend(new ItemRow("new", 0, Ui.Get("items.new"), "", CanLink: true, IsHeader: true));
    }

    private IEnumerable<ItemRow> ToolRows() => _tools.Tools.SelectMany(tool => RowsOf(tool, 0));

    private IEnumerable<ItemRow> RowsOf(ToolTreeItem item, int level)
    {
        var key = item.Switch is { } target ? $"{target.Kind}:{target.Uuid}" : $"subtool:{item.SubToolUuid}";
        yield return new ItemRow(key, level, item.Name, item.Detail, _slots.CanLink(item), IsHeader: item.SubToolUuid is null) { Tool = item };
        foreach (var row in item.Children.SelectMany(child => RowsOf(child, level + 1)))
        {
            yield return row;
        }
    }

    private IEnumerable<ItemRow> FeatureRows()
    {
        foreach (var group in _features.Rows.GroupBy(row => row.Group))
        {
            yield return new ItemRow($"features:{group.Key}", 0, group.Key, "", CanLink: true, IsHeader: true);
            foreach (var row in group)
            {
                yield return new ItemRow($"feature:{row.Item.Id}", 1, row.Name, row.Detail, _slots.CanLink(row)) { Feature = row };
            }
        }
    }
}

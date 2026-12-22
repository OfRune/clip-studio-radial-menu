using System.ComponentModel;
using PaletteNudge.Relay;
using PaletteNudge.Strings;

namespace PaletteNudge.Features;

/// <summary>기능 고르기 목록의 한 줄.</summary>
/// <param name="Group">목록에서 묶어 보일 이름. 먼저 볼 기능, 매크로, 단축키 기능.</param>
/// <param name="Keys">보낼 키 순서. 고를 수 없으면 null.</param>
/// <param name="Detail">작업 단계와 단축키, 또는 고를 수 없는 이유.</param>
internal sealed record FeatureRow(FeatureItem Item, string Group, KeySequence? Keys, string Detail)
{
    public string Name => Item.Name;

    public string Description => Item.Description;

    public bool CanPick => Keys is not null;
}

/// <summary>
/// 기능 고르기 목록(shortcut-mapping FR-003, D13, D17). 먼저 볼 기능, 매크로, 단축키 기능 순서로 묶고, 묶음 안에서는 고를 수 있는 것을 먼저 보인다.
/// 이름, 설명, 작업 단계로 찾는다.
/// </summary>
internal sealed class FeatureListViewModel : INotifyPropertyChanged
{
    private readonly FeatureDb _db;
    private FeatureKeys _keys;
    private string _searchText = "";
    private IReadOnlyList<FeatureRow> _rows = [];

    public FeatureListViewModel(FeatureDb db, FeatureKeys keys)
    {
        (_db, _keys) = (db, keys);
        Update();
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public string SearchText
    {
        get => _searchText;
        set
        {
            _searchText = value;
            Update();
        }
    }

    /// <summary>찾은 줄. 묶음 순서대로다.</summary>
    public IReadOnlyList<FeatureRow> Rows => _rows;

    /// <summary>사용자의 단축키 파일을 읽지 못해 CSP 기본 단축키를 보낸다는 안내. 읽었으면 빈 문자열.</summary>
    public string NoticeText => _keys.UsesDefaults ? Ui.Get("features.usesDefaults") : "";

    /// <summary>다시 읽은 사용자의 단축키로 목록을 다시 만든다.</summary>
    public void UseKeys(FeatureKeys keys)
    {
        _keys = keys;
        Update();
    }

    private void Update()
    {
        var found = _db.Search(_searchText);
        _rows =
        [
            .. RowsOf(found.Where(item => item.IsFirst), Ui.Get("features.group.first")),
            .. RowsOf(found.Where(item => !item.IsFirst && item.Kind == FeatureKind.Macro), Ui.Get("features.group.macro")),
            .. RowsOf(found.Where(item => !item.IsFirst && item.Kind == FeatureKind.Shortcut), Ui.Get("features.group.shortcut")),
        ];
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
    }

    private IEnumerable<FeatureRow> RowsOf(IEnumerable<FeatureItem> items, string group) =>
        items.Select(item => ToRow(item, group)).OrderBy(row => !row.CanPick);

    private FeatureRow ToRow(FeatureItem item, string group)
    {
        var (sequence, problem) = _keys.ToSequence(item, _db);
        var kind = item.Kind == FeatureKind.Macro ? Ui.Get("features.kind.macro") : Ui.Get("features.kind.shortcut");
        return new FeatureRow(item, group, sequence, Ui.Format("features.detail", kind, item.Stage, sequence?.StepsText ?? problem));
    }
}

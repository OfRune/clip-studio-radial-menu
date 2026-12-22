using System.Collections.ObjectModel;
using System.ComponentModel;
using PaletteNudge.Settings;
using PaletteNudge.Slots;
using PaletteNudge.Strings;

namespace PaletteNudge.Presets;

/// <summary>프리셋 목록의 한 줄. 목록에서 고른 줄이 풀리지 않도록 이름과 상태만 바꾼다.</summary>
internal sealed class PresetRow(string name) : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    public string Name { get; private set; } = name;

    /// <summary>적용 중인지와 그 뒤에 연결을 바꿨는지. 적용 중이 아니면 빈 문자열.</summary>
    public string State { get; private set; } = "";

    internal void Set(string name, string state)
    {
        (Name, State) = (name, state);
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
    }
}

/// <summary>
/// 프리셋 저장, 적용, 이름 변경, 삭제(preset FR-011~013). 프리셋에는 슬롯 8개의 연결만 넣고 슬롯 키는 넣지 않는다.
/// 덮어쓰기, 저장하지 않은 연결을 바꾸는 적용, 삭제는 사용자 확인을 받는다.
/// </summary>
internal sealed class PresetListViewModel : INotifyPropertyChanged
{
    public const int MaxCount = 20;
    public const int MaxNameLength = 20;

    private readonly SlotListViewModel _slots;
    private readonly Func<string, bool> _confirm;
    private readonly List<PresetSettings> _presets;
    private readonly ObservableCollection<PresetRow> _rows = [];
    private string? _active;
    private string _nameText = "";
    private PresetRow? _selected;
    private string _messageText = "";

    /// <param name="confirm">문구를 보이고 사용자가 "예"를 눌렀는지 돌려준다.</param>
    public PresetListViewModel(IReadOnlyList<PresetSettings> saved, string? active, SlotListViewModel slots, Func<string, bool> confirm)
    {
        (_slots, _confirm) = (slots, confirm);
        // 설정 파일을 직접 고쳐 이름이 겹치거나 비었거나 20개를 넘을 수 있다. 앞의 것만 쓴다
        _presets = [.. saved.Where(preset => IsValidName(preset.Name)).DistinctBy(preset => preset.Name.Trim()).Take(MaxCount)];
        _active = _presets.Any(preset => preset.Name == active) ? active : null;
        foreach (var preset in _presets)
        {
            _rows.Add(new PresetRow(preset.Name));
        }

        UpdateRows();
        // 적용한 뒤 연결을 바꾸면 "바뀐 연결 있음"으로 보인다
        slots.Changed += (_, _) => UpdateRows();
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>저장할 값(프리셋 목록이나 적용 중인 프리셋)이 바뀌었다.</summary>
    public event EventHandler? Changed;

    /// <summary>저장 순서대로의 줄. 같은 객체를 계속 쓴다.</summary>
    public ObservableCollection<PresetRow> Presets => _rows;

    public IReadOnlyList<PresetSettings> Saved => _presets;

    public string? ActiveName => _active;

    /// <summary>트레이 메뉴처럼 목록에서 바로 적용할 프리셋 이름들.</summary>
    public IReadOnlyList<string> Names => [.. _presets.Select(preset => preset.Name)];

    public string NameText
    {
        get => _nameText;
        set
        {
            _nameText = value;
            Notify();
        }
    }

    public PresetRow? Selected
    {
        get => _selected;
        set
        {
            _selected = value;
            if (value is not null)
            {
                _nameText = value.Name;
            }

            Notify();
        }
    }

    /// <summary>마지막 동작의 결과나 할 수 없는 이유.</summary>
    public string MessageText => _messageText;

    public string CountText => Ui.Format("preset.count", _presets.Count, MaxCount);

    public string EmptyText => _presets.Count == 0 ? Ui.Get("preset.empty") : "";

    public bool CanSave => IsValidName(_nameText);

    public bool CanChangeSelected => _selected is not null;

    /// <summary>지금 슬롯 연결을 적은 이름으로 저장한다. 같은 이름이 있으면 덮어쓸지 묻는다(FR-011).</summary>
    public void Save()
    {
        var name = _nameText.Trim();
        if (!IsValidName(name))
        {
            Show(Ui.Get("preset.problem.name"));
            return;
        }

        var index = _presets.FindIndex(preset => preset.Name == name);
        if (index < 0 && _presets.Count >= MaxCount)
        {
            Show(Ui.Format("preset.problem.full", MaxCount));
            return;
        }

        if (index >= 0 && !_confirm(Ui.Format("preset.confirm.overwrite", name)))
        {
            return;
        }

        var preset = new PresetSettings { Name = name, Slots = _slots.LinksToSettings() };
        if (index >= 0)
        {
            _presets[index] = preset;
        }
        else
        {
            _presets.Add(preset);
            _rows.Add(new PresetRow(name));
        }

        _active = name;
        _selected = _rows.First(row => row.Name == name);
        Commit(Ui.Format("preset.saved", name));
    }

    /// <summary>고른 프리셋을 적용한다(FR-012).</summary>
    public void ApplySelected()
    {
        if (_selected is { } row)
        {
            Apply(row.Name);
        }
    }

    /// <summary>
    /// 프리셋의 연결로 슬롯 8개의 연결을 바꾼다. 지금 연결이 어느 프리셋에도 저장되어 있지 않으면 바뀐다고 알리고 확인을 받는다(FR-012).
    /// </summary>
    /// <returns>적용했으면 true.</returns>
    public bool Apply(string name)
    {
        if (_presets.FirstOrDefault(preset => preset.Name == name) is not { } preset)
        {
            return false;
        }

        if (!_presets.Any(Matches) && !_confirm(Ui.Format("preset.confirm.apply", name)))
        {
            return false;
        }

        _slots.ApplyLinks(preset.Slots);
        _active = name;
        Commit(Ui.Format("preset.applied", name));
        return true;
    }

    /// <summary>고른 프리셋의 이름을 이름 칸의 이름으로 바꾼다. 다른 프리셋과 같은 이름이면 바꾸지 않는다(FR-013).</summary>
    public void RenameSelected()
    {
        if (_selected is not { } row)
        {
            return;
        }

        var name = _nameText.Trim();
        if (!IsValidName(name))
        {
            Show(Ui.Get("preset.problem.name"));
            return;
        }

        if (name == row.Name)
        {
            return;
        }

        if (_presets.Any(preset => preset.Name == name))
        {
            Show(Ui.Format("preset.problem.taken", name));
            return;
        }

        var before = row.Name;
        var index = _presets.FindIndex(preset => preset.Name == before);
        _presets[index] = _presets[index] with { Name = name };
        if (_active == before)
        {
            _active = name;
        }

        Commit(Ui.Format("preset.renamed", before, name));
    }

    /// <summary>고른 프리셋을 확인을 받고 지운다. 적용 중인 프리셋이어도 슬롯 연결은 그대로 둔다(FR-013).</summary>
    public void DeleteSelected()
    {
        if (_selected is not { } row || !_confirm(Ui.Format("preset.confirm.delete", row.Name)))
        {
            return;
        }

        _presets.RemoveAll(preset => preset.Name == row.Name);
        _rows.Remove(row);
        if (_active == row.Name)
        {
            _active = null;
        }

        _selected = null;
        Commit(Ui.Format("preset.deleted", row.Name));
    }

    private static bool IsValidName(string name) => name.Trim().Length is >= 1 and <= MaxNameLength;

    /// <summary>지금 슬롯 연결이 이 프리셋과 같은지. CSP에서 따라 바뀌는 서브툴 이름은 보지 않는다.</summary>
    private bool Matches(PresetSettings preset)
    {
        var current = _slots.LinksToSettings();
        return current.All(slot => Same(slot.Link, preset.Slots.FirstOrDefault(saved => saved.No == slot.No)?.Link));
    }

    private static bool Same(SlotLinkSettings? left, SlotLinkSettings? right) =>
        left is null || right is null ? left is null && right is null
        : left with { SubtoolName = "" } == right with { SubtoolName = "" };

    private void Commit(string message)
    {
        _messageText = message;
        UpdateRows();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void UpdateRows()
    {
        foreach (var (row, preset) in _rows.Zip(_presets))
        {
            row.Set(
                preset.Name,
                preset.Name != _active ? "" : Matches(preset) ? Ui.Get("preset.active") : Ui.Get("preset.activeChanged"));
        }

        Notify();
    }

    private void Show(string message)
    {
        _messageText = message;
        Notify();
    }

    private void Notify() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
}

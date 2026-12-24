using System.Collections.ObjectModel;
using System.ComponentModel;
using PaletteNudge.Settings;
using PaletteNudge.Slots;
using PaletteNudge.Strings;

namespace PaletteNudge.Presets;

/// <summary>세트 목록의 한 줄. 목록에서 고른 줄이 풀리지 않도록 이름만 바꾼다.</summary>
internal sealed class PresetRow(string name) : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    public string Name { get; private set; } = name;

    internal void Rename(string name)
    {
        Name = name;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Name)));
    }
}

/// <summary>
/// 세트(프리셋) 전환, 만들기, 이름 변경, 삭제(preset FR-011~013). 세트에는 슬롯 8개의 연결만 넣고 슬롯 키는 넣지 않는다.
/// 지금 슬롯 연결은 늘 지금 세트에 들어 있고, 연결을 바꾸면 바로 지금 세트에 반영한다.
/// </summary>
internal sealed class PresetListViewModel : INotifyPropertyChanged
{
    public const int MaxCount = 20;
    public const int MaxNameLength = 20;

    private readonly SlotListViewModel _slots;
    private readonly Func<string, bool> _confirm;
    private readonly List<PresetSettings> _presets;
    private readonly ObservableCollection<PresetRow> _rows;
    private int _active;
    private bool _isSwitching;
    private string _nameText;
    private string _messageText = "";

    /// <param name="saved"><see cref="PresetStart"/>로 맞춘 세트 목록. 하나 이상이다.</param>
    /// <param name="active">지금 세트의 이름. 이 세트의 연결은 슬롯 연결과 같다.</param>
    /// <param name="confirm">문구를 보이고 사용자가 "예"를 눌렀는지 돌려준다.</param>
    public PresetListViewModel(IReadOnlyList<PresetSettings> saved, string? active, SlotListViewModel slots, Func<string, bool> confirm)
    {
        (_slots, _confirm) = (slots, confirm);
        _presets = [.. saved];
        _rows = [.. saved.Select(preset => new PresetRow(preset.Name))];
        _active = Math.Max(0, _presets.FindIndex(preset => preset.Name == active));
        _nameText = ActiveName;
        slots.Changed += (_, _) =>
        {
            if (!_isSwitching)
            {
                StoreLinks();
                Changed?.Invoke(this, EventArgs.Empty);
                Show("");
            }
        };
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>저장할 값(슬롯, 세트 목록, 지금 세트)이 바뀌었다. 슬롯과 지금 세트가 같아진 뒤에 한 번 알린다.</summary>
    public event EventHandler? Changed;

    /// <summary>만든 순서대로의 줄. 같은 객체를 계속 쓴다.</summary>
    public ObservableCollection<PresetRow> Presets => _rows;

    public IReadOnlyList<PresetSettings> Saved => _presets;

    public string ActiveName => _presets[_active].Name;

    /// <summary>트레이 메뉴처럼 목록에서 바로 고를 세트 이름들.</summary>
    public IReadOnlyList<string> Names => [.. _presets.Select(preset => preset.Name)];

    /// <summary>지금 세트의 줄. 다른 줄로 바꾸면 그 세트로 전환한다.</summary>
    public PresetRow? Current
    {
        get => _rows[_active];
        set
        {
            // 목록에서 줄이 빠질 때 화면이 null을 넣는다. 지금 세트는 늘 있으므로 무시한다
            if (value is not null)
            {
                Apply(value.Name);
            }
        }
    }

    /// <summary>이름 변경 칸의 글자.</summary>
    public string NameText
    {
        get => _nameText;
        set
        {
            _nameText = value;
            Notify();
        }
    }

    /// <summary>이름 입력칸을 열어 두었는지. 세트를 바꾸면 닫힌다.</summary>
    public bool IsRenaming { get; private set; }

    /// <summary>마지막 동작의 결과나 할 수 없는 이유.</summary>
    public string MessageText => _messageText;

    /// <summary>세트 줄 아래에 보일 문구. 마지막 결과와, 누를 수 없는 버튼이 있으면 그 이유다.</summary>
    public string StatusText => string.Join(". ", new[] { _messageText, LimitText }.Where(text => text != ""));

    /// <summary>다른 세트가 있어 이전·다음으로 넘길 수 있는지.</summary>
    public bool CanMove => _presets.Count > 1;

    public string CountText => Ui.Format("preset.count", _presets.Count, MaxCount);

    /// <summary>더 만들 수 있는 세트 수.</summary>
    public int Room => Math.Max(0, MaxCount - _presets.Count);

    public bool CanAdd => Room > 0;

    public bool CanDelete => _presets.Count > 1;

    /// <summary>새 세트나 삭제 버튼을 누를 수 없는 이유. 둘 다 누를 수 있으면 빈 문자열.</summary>
    public string LimitText => !CanAdd ? Ui.Format("preset.problem.full", MaxCount) : !CanDelete ? Ui.Get("preset.problem.last") : "";

    /// <summary>지금 세트에서 되돌릴 연결 변경이 있는지.</summary>
    public bool CanUndo => _slots.CanUndo;

    /// <summary>지금 세트의 마지막 연결 변경을 되돌린다(ui-ux FR-042).</summary>
    public void Undo()
    {
        if (CanUndo)
        {
            _slots.Undo();
            Show(Ui.Get("preset.undone"));
        }
    }

    /// <summary>빈 세트를 만들어 지금 세트로 삼는다(FR-011).</summary>
    public void Add()
    {
        if (!CanAdd)
        {
            return;
        }

        var preset = new PresetSettings { Name = NewName(_presets) };
        _presets.Add(preset);
        _rows.Add(new PresetRow(preset.Name));
        SwitchTo(_presets.Count - 1);
        Commit(Ui.Format("preset.added", preset.Name));
    }

    /// <summary>지금 세트를 바꾼다. 슬롯 8개의 연결이 그 세트의 연결로 바뀌고 슬롯 키는 그대로다(FR-012).</summary>
    /// <returns>전환했거나 이미 지금 세트이면 true.</returns>
    public bool Apply(string name)
    {
        var index = _presets.FindIndex(preset => preset.Name == name);
        if (index < 0)
        {
            return false;
        }

        if (index != _active)
        {
            SwitchTo(index);
            Commit(Ui.Format("preset.applied", name));
        }

        return true;
    }

    /// <summary>만든 순서대로 앞뒤 세트로 바꾼다. 끝에서는 반대쪽 끝으로 간다(FR-012).</summary>
    /// <param name="step">다음은 1, 이전은 -1.</param>
    public void Move(int step) => Apply(_presets[(_active + step + _presets.Count) % _presets.Count].Name);

    /// <summary>지금 이름을 담은 이름 입력칸을 연다(FR-013).</summary>
    public void StartRename()
    {
        (IsRenaming, _nameText) = (true, ActiveName);
        Show("");
    }

    public void CancelRename()
    {
        (IsRenaming, _nameText) = (false, ActiveName);
        Show("");
    }

    /// <summary>지금 세트의 이름을 이름 칸의 이름으로 바꾼다. 다른 세트와 같은 이름이면 바꾸지 않는다(FR-013).</summary>
    public void Rename()
    {
        var before = ActiveName;
        var name = _nameText.Trim();
        if (!IsValidName(name))
        {
            Show(Ui.Get("preset.problem.name"));
            return;
        }

        if (name == before)
        {
            CancelRename();
            return;
        }

        if (IsTaken(_presets.Where(preset => preset.Name != before), name))
        {
            Show(Ui.Format("preset.problem.taken", name));
            return;
        }

        _presets[_active] = _presets[_active] with { Name = name };
        _rows[_active].Rename(name);
        Commit(Ui.Format("preset.renamed", before, name));
    }

    /// <summary>
    /// 지금 세트를 확인을 받고 지운다. 다음 세트(마지막이면 이전 세트)가 지금 세트가 된다. 하나뿐이면 지우지 않는다(FR-013).
    /// </summary>
    public void Delete()
    {
        var name = ActiveName;
        if (!CanDelete || !_confirm(Ui.Format("preset.confirm.delete", name)))
        {
            return;
        }

        var index = _active;
        _presets.RemoveAt(index);
        SwitchTo(Math.Min(index, _presets.Count - 1));
        _rows.RemoveAt(index);
        Commit(Ui.Format("preset.deleted", name));
    }

    /// <summary>
    /// 다른 PC에서 내보낸 세트를 목록 끝에 더한다(settings-storage FR-015). 이름이 겹치면 번호를 붙이고, 지금 세트와 있던 세트는 바꾸지 않는다.
    /// </summary>
    /// <returns>더한 세트 수. 자리가 모자라면 앞에서부터 더한다.</returns>
    public int Import(IReadOnlyList<PresetSettings> presets)
    {
        var added = presets.Take(Room).ToList();
        foreach (var preset in added)
        {
            var name = FreeName(preset.Name.Trim());
            _presets.Add(preset with { Name = name });
            _rows.Add(new PresetRow(name));
        }

        if (added.Count > 0)
        {
            Changed?.Invoke(this, EventArgs.Empty);
            Notify();
        }

        return added.Count;
    }

    internal static bool IsValidName(string name) => name.Trim().Length is >= 1 and <= MaxNameLength;

    internal static bool IsTaken(IEnumerable<PresetSettings> presets, string name) => presets.Any(preset => preset.Name.Trim() == name);

    /// <summary>새 세트의 이름. 쓰지 않은 가장 작은 번호를 붙인다.</summary>
    internal static string NewName(IReadOnlyList<PresetSettings> presets) => FirstFree(presets, 1, number => Ui.Format("preset.newName", number));

    internal static string FirstFree(IReadOnlyList<PresetSettings> presets, int start, Func<int, string> nameOf)
    {
        var number = start;
        while (IsTaken(presets, nameOf(number)))
        {
            number++;
        }

        return nameOf(number);
    }

    /// <summary>겹치면 번호를 붙인 이름. 번호까지 <see cref="MaxNameLength"/>를 넘지 않게 앞 이름을 줄인다.</summary>
    private string FreeName(string name) => !IsTaken(_presets, name)
        ? name
        : FirstFree(_presets, 2, number =>
        {
            var suffix = $" {number}";
            var length = Math.Min(name.Length, MaxNameLength - suffix.Length);
            // 이모지처럼 두 칸을 쓰는 글자의 가운데를 자르지 않는다
            length -= char.IsHighSurrogate(name[length - 1]) ? 1 : 0;
            return name[..length].TrimEnd() + suffix;
        });

    private void SwitchTo(int index)
    {
        _active = index;
        _isSwitching = true;
        try
        {
            _slots.ApplyLinks(_presets[index].Slots);
        }
        finally
        {
            _isSwitching = false;
        }

        StoreLinks();
    }

    private void StoreLinks() => _presets[_active] = _presets[_active] with { Slots = _slots.LinksToSettings() };

    private void Commit(string message)
    {
        (IsRenaming, _nameText) = (false, ActiveName);
        Changed?.Invoke(this, EventArgs.Empty);
        Show(message);
    }

    private void Show(string message)
    {
        _messageText = message;
        Notify();
    }

    private void Notify() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
}

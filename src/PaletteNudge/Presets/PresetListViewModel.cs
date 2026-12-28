using System.Collections.ObjectModel;
using System.ComponentModel;
using PaletteNudge.Settings;
using PaletteNudge.Slots;
using PaletteNudge.Strings;

namespace PaletteNudge.Presets;

/// <summary>세트 목록의 한 줄과 그 세트의 세트 키(ui-ux FR-036). 목록에서 고른 줄이 풀리지 않도록 이름만 바꾼다.</summary>
/// <param name="number">앱이 켜져 있는 동안 세트를 구분하는 번호. 1부터이고, 지운 세트의 번호는 다시 쓰지 않는다.</param>
/// <param name="findProblem">쓸 수 없는 키면 이유를, 쓸 수 있으면 null을 돌려준다.</param>
internal sealed class PresetRow(int number, string name, int? virtualKey, Func<KeyInput, int, string?> findProblem) : KeyInput(virtualKey)
{
    public int Number => number;

    public string Name { get; private set; } = name;

    public override string Title => Ui.Format("preset.keyOwner", Name);

    public override string KeyInputName => Ui.Format("preset.keyInputName", Name, KeyName);

    public override string ClearName => Ui.Format("preset.keyClearName", Name);

    internal void Rename(string name)
    {
        Name = name;
        NotifyAll();
    }

    protected override string? FindProblem(int virtualKey) => findProblem(this, virtualKey);
}

/// <summary>
/// 편집할 세트(프리셋) 고르기, 만들기, 이름 변경, 삭제(preset FR-011~013). 세트에는 슬롯 8개의 연결과 세트 키가 있다.
/// 편집할 세트는 설정 창에서 보고 고치는 대상일 뿐이라 CSP에서의 동작과 상관없고 저장하지 않는다. 연결을 바꾸면 바로 그 세트에 반영한다.
/// </summary>
internal sealed class PresetListViewModel : INotifyPropertyChanged
{
    public const int MaxCount = 20;
    public const int MaxNameLength = 20;

    private readonly SlotListViewModel _slots;
    private readonly Func<string, bool> _confirm;
    private readonly List<PresetSettings> _presets;
    private readonly ObservableCollection<PresetRow> _rows;
    private int _current;

    /// <summary>슬롯 목록을 바꾸는 중인지. 그동안의 알림은 사용자가 연결을 바꾼 것이 아니다.</summary>
    private bool _isUpdatingSlots;
    private int _lastNumber;
    private string _nameText;
    private string _messageText = "";

    /// <param name="saved"><see cref="PresetStart"/>로 맞춘 세트 목록. 하나 이상이다.</param>
    /// <param name="confirm">문구를 보이고 사용자가 "예"를 눌렀는지 돌려준다.</param>
    public PresetListViewModel(IReadOnlyList<PresetSettings> saved, SlotListViewModel slots, Func<string, bool> confirm)
    {
        (_slots, _confirm) = (slots, confirm);
        _presets = [.. saved];
        _rows = [];
        foreach (var preset in saved)
        {
            // 설정 파일을 직접 고쳐 쓸 수 없는 키나 겹치는 키가 들어 있을 수 있다. 그런 세트는 키를 비워 둔다
            var key = preset.Key?.Vk;
            var isUsable = key is { } value && SlotKeyRules.FindProblem(value) is null
                && !slots.AppKeys.Contains(value) && _rows.All(row => row.VirtualKey != value);
            AddRow(preset.Name, isUsable ? key : null);
        }

        ShareKeys();
        UpdateSlots(() => slots.ApplyLinks(_presets[0].Slots));
        _nameText = CurrentName;
        slots.Changed += (_, _) =>
        {
            if (!_isUpdatingSlots)
            {
                StoreLinks();
                Changed?.Invoke(this, EventArgs.Empty);
                Show("");
            }
        };
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>저장할 값(바로 실행 키, 세트 목록)이 바뀌었다. 슬롯과 편집할 세트가 같아진 뒤에 한 번 알린다.</summary>
    public event EventHandler? Changed;

    /// <summary>만든 순서대로의 줄. 같은 객체를 계속 쓴다.</summary>
    public ObservableCollection<PresetRow> Presets => _rows;

    public IReadOnlyList<PresetSettings> Saved => _presets;

    public string CurrentName => _presets[_current].Name;

    public IReadOnlyList<string> Names => [.. _presets.Select(preset => preset.Name)];

    /// <summary>편집할 세트의 줄. 다른 줄로 바꾸면 그 세트의 슬롯을 보인다.</summary>
    public PresetRow? Current
    {
        get => _rows[_current];
        set
        {
            // 목록에서 줄이 빠질 때 화면이 null을 넣는다. 편집할 세트는 늘 있으므로 무시한다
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

    /// <summary>편집할 세트에서 되돌릴 연결 변경이 있는지.</summary>
    public bool CanUndo => _slots.CanUndo;

    /// <summary>편집할 세트의 마지막 연결 변경을 되돌린다(ui-ux FR-042).</summary>
    public void Undo()
    {
        if (CanUndo)
        {
            _slots.Undo();
            Show(Ui.Get("preset.undone"));
        }
    }

    /// <summary>빈 세트를 만들어 편집할 세트로 삼는다(FR-011).</summary>
    public void Add()
    {
        if (!CanAdd)
        {
            return;
        }

        var preset = new PresetSettings { Name = NewName(_presets) };
        _presets.Add(preset);
        AddRow(preset.Name, null);
        ShareKeys();
        SwitchTo(_presets.Count - 1);
        Commit(Ui.Format("preset.added", preset.Name));
    }

    /// <summary>편집할 세트를 바꾼다. 저장할 값은 바뀌지 않는다(FR-012).</summary>
    /// <returns>그 이름의 세트가 있으면 true.</returns>
    public bool Apply(string name)
    {
        var index = _presets.FindIndex(preset => preset.Name == name);
        if (index < 0)
        {
            return false;
        }

        if (index != _current)
        {
            SwitchTo(index);
            (IsRenaming, _nameText) = (false, CurrentName);
            Show(Ui.Format("preset.applied", name));
        }

        return true;
    }

    /// <summary>설정 창을 열 때 첫 세트를 고른다. 이름을 바꾸던 중이면 그만둔다.</summary>
    public void SelectFirst()
    {
        if (_current != 0)
        {
            SwitchTo(0);
        }

        CancelRename();
    }

    /// <summary>만든 순서대로 앞뒤 세트로 바꾼다. 끝에서는 반대쪽 끝으로 간다(FR-012).</summary>
    /// <param name="step">다음은 1, 이전은 -1.</param>
    public void Move(int step) => Apply(_presets[(_current + step + _presets.Count) % _presets.Count].Name);

    /// <summary>지금 이름을 담은 이름 입력칸을 연다(FR-013).</summary>
    public void StartRename()
    {
        (IsRenaming, _nameText) = (true, CurrentName);
        Show("");
    }

    public void CancelRename()
    {
        (IsRenaming, _nameText) = (false, CurrentName);
        Show("");
    }

    /// <summary>편집할 세트의 이름을 이름 칸의 이름으로 바꾼다. 다른 세트와 같은 이름이면 바꾸지 않는다(FR-013).</summary>
    public void Rename()
    {
        var before = CurrentName;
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

        _presets[_current] = _presets[_current] with { Name = name };
        _rows[_current].Rename(name);
        ShareKeys();
        Commit(Ui.Format("preset.renamed", before, name));
    }

    /// <summary>
    /// 편집할 세트를 확인을 받고 지운다. 다음 세트(마지막이면 이전 세트)가 편집할 세트가 된다. 하나뿐이면 지우지 않는다(FR-013).
    /// </summary>
    public void Delete()
    {
        var name = CurrentName;
        if (!CanDelete || !_confirm(Ui.Format("preset.confirm.delete", name)))
        {
            return;
        }

        var index = _current;
        _presets.RemoveAt(index);
        SwitchTo(Math.Min(index, _presets.Count - 1));
        _rows.RemoveAt(index);
        ShareKeys();
        Commit(Ui.Format("preset.deleted", name));
    }

    /// <summary>
    /// 다른 PC에서 내보낸 세트를 목록 끝에 더한다(settings-storage FR-015). 이름이 겹치면 번호를 붙이고, 편집할 세트와 있던 세트는 바꾸지 않는다.
    /// </summary>
    /// <returns>더한 세트 수. 자리가 모자라면 앞에서부터 더한다.</returns>
    public int Import(IReadOnlyList<PresetSettings> presets)
    {
        var added = presets.Take(Room).ToList();
        foreach (var preset in added)
        {
            var name = FreeName(preset.Name.Trim());
            _presets.Add(preset with { Name = name });
            AddRow(name, null);
        }

        if (added.Count > 0)
        {
            ShareKeys();
            Changed?.Invoke(this, EventArgs.Empty);
            Notify();
        }

        return added.Count;
    }

    /// <summary>세트의 칸 8개를 지금 도구 정보로 확인한 것. 편집할 세트가 아니어도 된다.</summary>
    public IReadOnlyList<SlotRow> SlotsOf(PresetRow row) =>
        row == _rows[_current] ? _slots.Slots
        : _rows.IndexOf(row) is >= 0 and var index ? _slots.Read(_presets[index].Slots)
        : _slots.Read([]);

    /// <summary>세트에서 두 칸의 연결을 맞바꾸고 바로 저장한다(ui-ux FR-051). 편집할 세트가 아니어도 되고, 지운 세트면 아무것도 하지 않는다.</summary>
    public void Swap(PresetRow row, int from, int to)
    {
        var index = _rows.IndexOf(row);
        if (index == _current)
        {
            _slots.Swap(_slots.Slots[from - 1], _slots.Slots[to - 1]);
        }
        else if (index >= 0)
        {
            var links = _presets[index].Slots;
            _presets[index] = _presets[index] with
            {
                Slots =
                [
                    .. Enumerable.Range(1, SlotListViewModel.SlotCount).Select(number => new SlotSettings
                    {
                        No = number,
                        Link = links.FirstOrDefault(slot => slot?.No == (number == from ? to : number == to ? from : number))?.Link,
                    }),
                ],
            };
            Changed?.Invoke(this, EventArgs.Empty);
        }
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

    private void AddRow(string name, int? key)
    {
        var row = new PresetRow(++_lastNumber, name, key, _slots.FindProblem);
        row.KeyChanged += (_, _) =>
        {
            ShareKeys();
            Changed?.Invoke(this, EventArgs.Empty);
            Show("");
        };
        _rows.Add(row);
    }

    /// <summary>세트 키를 저장할 값에 넣고, 겹치는 키와 연결을 확인하는 슬롯 목록에 알린다.</summary>
    private void ShareKeys()
    {
        for (var index = 0; index < _rows.Count; index++)
        {
            if (_presets[index].Key?.Vk != _rows[index].VirtualKey)
            {
                _presets[index] = _presets[index] with { Key = _rows[index].ToSettings() };
            }
        }

        UpdateSlots(() => _slots.UseSetKeys([.. _rows]));
    }

    private void SwitchTo(int index)
    {
        _current = index;
        UpdateSlots(() => _slots.ApplyLinks(_presets[index].Slots));
    }

    private void UpdateSlots(Action update)
    {
        _isUpdatingSlots = true;
        try
        {
            update();
        }
        finally
        {
            _isUpdatingSlots = false;
        }
    }

    private void StoreLinks() => _presets[_current] = _presets[_current] with { Slots = _slots.LinksToSettings() };

    private void Commit(string message)
    {
        (IsRenaming, _nameText) = (false, CurrentName);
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

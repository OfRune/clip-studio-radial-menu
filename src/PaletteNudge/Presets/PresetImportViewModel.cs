using System.ComponentModel;
using PaletteNudge.Settings;
using PaletteNudge.Strings;

namespace PaletteNudge.Presets;

/// <summary>가져올 세트 목록의 한 줄.</summary>
internal sealed class PresetImportRow(PresetSettings preset, Action changed) : INotifyPropertyChanged
{
    private bool _isChecked;

    public event PropertyChangedEventHandler? PropertyChanged;

    public PresetSettings Preset => preset;

    public string Name => preset.Name;

    public string LinksText => Ui.Format("presetImport.links", preset.Slots.Count(slot => slot.Link is not null));

    public bool IsChecked
    {
        get => _isChecked;
        set
        {
            if (_isChecked != value && (CanChange || !value))
            {
                _isChecked = value;
                changed();
            }
        }
    }

    /// <summary>고른 줄은 언제든 풀 수 있고, 새로 고르는 것은 자리가 남았을 때만 된다.</summary>
    public bool CanChange { get; private set; }

    internal void Use(bool hasRoom)
    {
        CanChange = _isChecked || hasRoom;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
    }
}

/// <summary>파일에서 읽은 세트 중 가져올 것을 고른다(settings-storage FR-015). 남은 자리만큼만 고를 수 있다.</summary>
internal sealed class PresetImportViewModel : INotifyPropertyChanged
{
    private readonly int _room;

    /// <param name="room">더 만들 수 있는 세트 수. 처음에는 앞에서부터 이만큼 골라 둔다.</param>
    public PresetImportViewModel(IReadOnlyList<PresetSettings> presets, int room)
    {
        _room = Math.Max(0, room);
        Rows = [.. presets.Select(preset => new PresetImportRow(preset, Update))];
        Update();
        foreach (var row in Rows.Take(_room))
        {
            row.IsChecked = true;
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public IReadOnlyList<PresetImportRow> Rows { get; }

    public IReadOnlyList<PresetSettings> Selected => [.. Rows.Where(row => row.IsChecked).Select(row => row.Preset)];

    public bool CanImport => Rows.Any(row => row.IsChecked);

    /// <summary>모두 고를 수 없는 이유. 모두 고를 수 있으면 빈 문자열.</summary>
    public string LimitText => Rows.Count > _room ? Ui.Format("presetImport.limit", PresetListViewModel.MaxCount, _room) : "";

    private void Update()
    {
        var hasRoom = Rows.Count(row => row.IsChecked) < _room;
        foreach (var row in Rows)
        {
            row.Use(hasRoom);
        }

        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
    }
}

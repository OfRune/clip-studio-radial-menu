using System.ComponentModel;
using PaletteNudge.Settings;
using PaletteNudge.Slots;
using PaletteNudge.Strings;

namespace PaletteNudge.Overlay;

/// <summary>오버레이의 아이콘 하나. 슬롯 번호를 보인다(mapping-overlay FR-009).</summary>
internal sealed class OverlayIcon(int number) : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    public int Number => number;

    /// <summary>슬롯 키를 누르면 보낼 수 있는지. 슬롯 키나 쓸 수 있는 연결이 없으면 빈 아이콘으로 보인다.</summary>
    public bool IsReady { get; private set; }

    /// <summary>마우스를 올렸을 때 보일 슬롯 키, 표시 이름, 설명.</summary>
    public string ToolTipText { get; private set; } = "";

    /// <summary>슬롯 키로 보낸 직후 잠깐 강조한다(FR-010).</summary>
    public bool IsFlashing { get; private set; }

    internal void Update(SlotRow slot)
    {
        IsReady = slot.VirtualKey is not null && slot.Keys is not null;
        var key = slot.VirtualKey is { } virtualKey ? SlotKeyRules.NameOf(virtualKey) : null;
        var title = (key, slot.Link) switch
        {
            (null, null) => Ui.Format("overlay.empty", number),
            (_, null) => Ui.Format("overlay.emptyWithKey", number, key),
            (null, { } link) => link.Label,
            ({ } name, { } link) => Ui.Format("overlay.keyAndLabel", name, link.Label),
        };
        ToolTipText = slot.Link?.Description is { Length: > 0 } description ? $"{title}\n{description}" : title;
        Notify();
    }

    internal void SetFlashing(bool isFlashing)
    {
        IsFlashing = isFlashing;
        Notify();
    }

    private void Notify() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
}

/// <summary>연결 상태 오버레이의 내용(mapping-overlay FR-009, FR-010, ui-ux FR-045).</summary>
internal sealed class OverlayViewModel : INotifyPropertyChanged
{
    /// <summary>슬롯 실행 강조를 보이는 시간(FR-010).</summary>
    public static readonly TimeSpan FlashTime = TimeSpan.FromMilliseconds(500);

    private readonly SlotListViewModel _slots;
    private readonly Func<TimeSpan, Task> _delay;
    private readonly Dictionary<int, int> _flashes = [];
    private OverlaySettings _settings;

    /// <param name="delay">기다린다. 시험에서는 흉내 낸다.</param>
    public OverlayViewModel(SlotListViewModel slots, OverlaySettings settings, Func<TimeSpan, Task> delay)
    {
        (_slots, _settings, _delay) = (slots, settings, delay);
        Icons = [.. slots.Slots.Select(slot => new OverlayIcon(slot.Number))];
        slots.Changed += (_, _) => Update();
        Update();
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public IReadOnlyList<OverlayIcon> Icons { get; }

    /// <summary>아이콘 한 개의 크기(화면 배율을 적용하기 전 픽셀). 기본은 40이다.</summary>
    public double IconSize => _settings.Size switch
    {
        OverlaySettings.Small => 32,
        OverlaySettings.Large => 52,
        _ => 40,
    };

    /// <summary>창의 불투명도(0.3~1).</summary>
    public double Opacity => Math.Clamp(_settings.Opacity, OverlaySettings.MinOpacity, OverlaySettings.MaxOpacity) / 100.0;

    public bool IsEnabled => _settings.Enabled;

    public OverlaySettings Settings => _settings;

    /// <summary>설정이 바뀌었다. 크기, 불투명도, 켜기를 바로 반영한다.</summary>
    public void UseSettings(OverlaySettings settings)
    {
        _settings = settings;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
    }

    /// <summary>슬롯 키로 키를 보낸 슬롯을 잠깐 강조한다(FR-010). 강조하는 중에 다시 보내면 그때부터 다시 잰다. 없는 슬롯 번호는 무시한다.</summary>
    public async Task FlashAsync(int number)
    {
        if (Icons.FirstOrDefault(icon => icon.Number == number) is not { } icon)
        {
            return;
        }

        var flash = _flashes[number] = _flashes.GetValueOrDefault(number) + 1;
        icon.SetFlashing(true);
        await _delay(FlashTime);
        if (_flashes[number] == flash)
        {
            icon.SetFlashing(false);
        }
    }

    private void Update()
    {
        foreach (var (icon, slot) in Icons.Zip(_slots.Slots))
        {
            icon.Update(slot);
        }
    }
}

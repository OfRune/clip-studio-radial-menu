using System.ComponentModel;
using PaletteNudge.Settings;
using PaletteNudge.Strings;

namespace PaletteNudge.Overlay;

/// <summary>설정 창의 오버레이 영역(ui-ux FR-045). 바꾼 값은 바로 알려 반영하고 저장하게 한다.</summary>
internal sealed class OverlaySettingsViewModel(OverlaySettings settings) : INotifyPropertyChanged
{
    private OverlaySettings _settings = settings;

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>사용자가 값을 바꿨다.</summary>
    public event Action<OverlaySettings>? Changed;

    public bool IsEnabled
    {
        get => _settings.Enabled;
        set => Change(_settings with { Enabled = value });
    }

    public bool IsSmall
    {
        get => _settings.Size == OverlaySettings.Small;
        set => ChangeSize(value, OverlaySettings.Small);
    }

    /// <summary>모르는 크기 값은 보통으로 본다.</summary>
    public bool IsNormal
    {
        get => _settings.Size is not (OverlaySettings.Small or OverlaySettings.Large);
        set => ChangeSize(value, OverlaySettings.Normal);
    }

    public bool IsLarge
    {
        get => _settings.Size == OverlaySettings.Large;
        set => ChangeSize(value, OverlaySettings.Large);
    }

    /// <summary>불투명도(%). 30~100으로 맞춘다.</summary>
    public int Opacity
    {
        get => Math.Clamp(_settings.Opacity, OverlaySettings.MinOpacity, OverlaySettings.MaxOpacity);
        set => Change(_settings with { Opacity = Math.Clamp(value, OverlaySettings.MinOpacity, OverlaySettings.MaxOpacity) });
    }

    public string OpacityText => Ui.Format("overlay.settings.opacityValue", Opacity);

    /// <summary>옮긴 위치를 지워 주 모니터의 아래쪽 가운데로 돌린다.</summary>
    public bool CanResetPosition => _settings.Position is not null;

    public void ResetPosition() => Change(_settings with { Position = null });

    /// <summary>다른 곳(오버레이의 우클릭 메뉴, 옮기기)에서 바뀐 값을 보인다. 다시 알리지 않는다.</summary>
    public void Use(OverlaySettings settings)
    {
        _settings = settings;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
    }

    private void ChangeSize(bool isChecked, string size)
    {
        // 라디오 단추는 고른 것만 true로 알리고, 풀린 쪽은 false로 알린다
        if (isChecked)
        {
            Change(_settings with { Size = size });
        }
    }

    private void Change(OverlaySettings settings)
    {
        if (settings == _settings)
        {
            return;
        }

        Use(settings);
        Changed?.Invoke(settings);
    }
}

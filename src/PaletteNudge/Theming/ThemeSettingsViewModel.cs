using System.ComponentModel;

namespace PaletteNudge.Theming;

/// <summary>설정 창에서 색 테마를 고르는 곳(app-ui FR-056). 고르면 바로 알려 반영하고 저장하게 한다.</summary>
internal sealed class ThemeSettingsViewModel(Theme theme) : INotifyPropertyChanged
{
    private Theme _theme = theme;

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>사용자가 다른 테마를 골랐다.</summary>
    public event Action<Theme>? Changed;

    public bool IsGray
    {
        get => _theme == Theme.Gray;
        set => Choose(value, Theme.Gray);
    }

    public bool IsDarkGray
    {
        get => _theme == Theme.DarkGray;
        set => Choose(value, Theme.DarkGray);
    }

    private void Choose(bool isChecked, Theme theme)
    {
        // 라디오 단추는 풀린 쪽도 false로 알린다
        if (!isChecked || theme == _theme)
        {
            return;
        }

        _theme = theme;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
        Changed?.Invoke(theme);
    }
}

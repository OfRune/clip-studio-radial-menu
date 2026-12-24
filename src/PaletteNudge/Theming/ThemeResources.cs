using System.Windows;
using System.Windows.Media;

namespace PaletteNudge.Theming;

/// <summary>
/// 테마의 색을 화면이 읽는 이름으로 담은 리소스. 앱의 리소스에서 이것만 바꾸면 열려 있는 창의 색도 모두 바뀐다(app-ui FR-056).
/// Theme.으로 시작하는 이름은 이 앱의 것이고, 나머지는 WPF의 어두운 모양(Fluent.Dark.xaml)이 쓰는 이름을 덮는다.
/// </summary>
internal sealed class ThemeResources : ResourceDictionary
{
    private static readonly Color Text = Color.FromRgb(0xF3, 0xF3, 0xF4);
    private static readonly Color MutedText = Color.FromRgb(0xC6, 0xC6, 0xCA);

    /// <summary>밝은 회색 카드 위에서도 읽히도록 기본 모양의 빨강보다 밝게 한다.</summary>
    private static readonly Color Critical = Color.FromRgb(0xFF, 0xB3, 0xBA);

    /// <summary>준비됨과 주의의 색. 기본 모양의 초록과 노랑은 어두운 화면에서 눈부셔 부드럽게 한다.</summary>
    private static readonly Color Success = Color.FromRgb(0x8F, 0xE0, 0xB0);
    private static readonly Color Caution = Color.FromRgb(0xFF, 0xC2, 0x7A);

    private static readonly string[] WindowKeys =
        ["ApplicationBackgroundBrush", "WindowBackground", "SolidBackgroundFillColorBaseBrush", "TextControlBackgroundFocused"];

    private static readonly string[] CardKeys =
    [
        "Theme.Card", "GroupBoxBackground", "ListBoxBackground", "ComboBoxDropDownBackground", "ContextMenuBackground",
        "FlyoutBackground", "ToolTipBackground", "ToolTipBackgroundBrush", "TabViewItemHeaderBackgroundSelected",
        "ScrollBarTrackFillPointerOver",
    ];

    private static readonly string[] ControlKeys =
    [
        "Theme.Control", "ButtonBackground", "ComboBoxBackground", "TextControlBackground", "ToggleButtonBackground",
        "DataGridHeaderBackground",
    ];

    private static readonly string[] ControlHoverKeys =
        ["ButtonBackgroundPointerOver", "ComboBoxBackgroundPointerOver", "TextControlBackgroundPointerOver", "ToggleButtonBackgroundPointerOver"];

    private static readonly string[] AccentKeys =
    [
        "Theme.Accent", "AccentFillColorDefaultBrush", "AccentFillColorSecondaryBrush", "AccentFillColorTertiaryBrush",
        "AccentFillColorSelectedTextBackgroundBrush", "TextControlSelectionHighlightColor",
        "AccentButtonBackground", "AccentButtonBackgroundPointerOver", "AccentButtonBackgroundPressed",
        "CheckBoxCheckBackgroundFillChecked", "CheckBoxCheckBackgroundFillCheckedPointerOver", "CheckBoxCheckBackgroundFillCheckedPressed",
        "RadioButtonOuterEllipseCheckedFill", "RadioButtonCheckOuterEllipseCheckedFillPointerOver", "RadioButtonCheckOuterEllipseCheckedFillPressed",
        "ListBoxItemSelectedBackgroundThemeBrush", "ListBoxItemSelectedBackgroundPointerOverThemeBrush",
        "ListBoxItemSelectedBackgroundPressedThemeBrush", "ListBoxItemBackgroundSelectedPressedThemeBrush",
        "DataGridRowSelectedBackgroundThemeBrush",
    ];

    private static readonly string[] AccentLightKeys =
    [
        "Theme.AccentLight", "AccentTextFillColorPrimaryBrush", "AccentTextFillColorSecondaryBrush", "AccentTextFillColorTertiaryBrush",
        "CheckBoxCheckBackgroundStrokeChecked", "CheckBoxCheckBackgroundStrokeCheckedPointerOver", "CheckBoxCheckBackgroundStrokeCheckedPressed",
        "RadioButtonOuterEllipseCheckedStroke", "RadioButtonOuterEllipseCheckedStrokePointerOver", "RadioButtonCheckOuterEllipseCheckedStrokePressed",
        "ComboBoxBorderBrushFocused", "ComboBoxItemPillFillBrush", "TextControlFocusedBorderBrush", "ListViewItemPillFillBrush",
        "ProgressBarForeground", "SliderThumbBackground", "SliderThumbBackgroundPointerOver",
    ];

    private static readonly string[] OnAccentKeys =
    [
        "Theme.Text", "TextOnAccentFillColorPrimaryBrush", "TextOnAccentFillColorSecondaryBrush",
        "AccentButtonForeground", "AccentButtonForegroundPointerOver", "AccentButtonForegroundPressed",
        "CheckBoxCheckGlyphForeground", "CheckBoxCheckGlyphForegroundPressed", "RadioButtonCheckGlyphFill",
        "DataGridRowSelectedForegroundThemeBrush",
    ];

    public ThemeResources(Theme theme)
    {
        Theme = theme;
        Put(theme.Window, WindowKeys);
        Put(theme.Window, "Theme.Center");
        Put(theme.Card, CardKeys);
        Put(theme.Control, ControlKeys);
        Put(theme.ControlHover, ControlHoverKeys);
        Put(theme.ControlHover, "Theme.ControlHover");
        Put(theme.Accent, AccentKeys);
        Put(theme.AccentLight, AccentLightKeys);
        Put(theme.EmptyPiece, "Theme.EmptyPiece");
        Put(theme.CirclePanel, "Theme.CirclePanel");
        Put(Text, OnAccentKeys);
        Put(MutedText, "Theme.MutedText");
        Put(Critical, "SystemFillColorCriticalBrush");
        Put(Success, "SystemFillColorSuccessBrush");
        Put(Caution, "SystemFillColorCautionBrush");
    }

    public Theme Theme { get; }

    /// <summary>앱 리소스의 테마를 바꾼다. 앞서 넣은 테마는 뺀다.</summary>
    public static void Apply(ResourceDictionary resources, Theme theme)
    {
        var dictionaries = resources.MergedDictionaries;
        var old = dictionaries.OfType<ThemeResources>().ToList();
        // 새 것을 먼저 넣어야 색이 없는 순간이 생기지 않는다
        dictionaries.Add(new ThemeResources(theme));
        old.ForEach(dictionary => dictionaries.Remove(dictionary));
    }

    private void Put(Color color, params string[] keys)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        foreach (var key in keys)
        {
            this[key] = brush;
        }
    }
}

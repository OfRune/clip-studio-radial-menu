using System.Windows;
using System.Windows.Media;
using PaletteNudge.Settings;
using PaletteNudge.Theming;

namespace PaletteNudge.Tests.Theming;

public sealed class ThemeTests
{
    [Theory]
    [InlineData("gray", "gray")]
    [InlineData("darkGray", "darkGray")]
    [InlineData("", "gray")]
    [InlineData("나중에 생긴 테마", "gray")]
    public void 저장한_이름의_테마를_찾고_모르는_이름이면_회색이다(string saved, string expected) =>
        Assert.Equal(expected, Theme.Find(saved).Id);

    [Fact]
    public void 처음_테마는_회색이다() => Assert.Equal(Theme.Gray, Theme.Find(new AppSettings().Theme));

    [Fact]
    public void 고른_테마만_한_번_알린다()
    {
        var settings = new ThemeSettingsViewModel(Theme.Gray);
        var changes = new List<Theme>();
        settings.Changed += changes.Add;

        settings.IsGray = true;
        settings.IsDarkGray = false;
        settings.IsDarkGray = true;
        settings.IsGray = false;

        Assert.Equal([Theme.DarkGray], changes);
        Assert.True(settings.IsDarkGray);
        Assert.False(settings.IsGray);
    }

    [Fact]
    public void 테마를_바꾸면_앞서_넣은_색만_바뀌고_다른_리소스는_그대로다()
    {
        var other = new ResourceDictionary { ["다른 것"] = 1 };
        var resources = new ResourceDictionary();
        resources.MergedDictionaries.Add(other);

        ThemeResources.Apply(resources, Theme.Gray);
        Assert.Equal(Theme.Gray.Window, ColorOf(resources, "ApplicationBackgroundBrush"));

        ThemeResources.Apply(resources, Theme.DarkGray);
        Assert.Equal(Theme.DarkGray.Window, ColorOf(resources, "ApplicationBackgroundBrush"));
        Assert.Equal(Theme.DarkGray.Accent, ColorOf(resources, "Theme.Accent"));
        Assert.Equal(2, resources.MergedDictionaries.Count);
        Assert.Contains(other, resources.MergedDictionaries);
    }

    [Theory]
    [InlineData("gray")]
    [InlineData("darkGray")]
    public void 글자는_바탕색과_충분히_구분된다(string id)
    {
        var resources = new ThemeResources(Theme.Find(id));

        foreach (var (text, background) in new[]
        {
            ("Theme.Text", "Theme.Accent"), ("Theme.Text", "Theme.Control"), ("Theme.Text", "Theme.Card"),
            ("Theme.MutedText", "Theme.EmptyPiece"), ("Theme.MutedText", "Theme.Center"),
            ("SystemFillColorCriticalBrush", "Theme.Card"), ("SystemFillColorCriticalBrush", "ApplicationBackgroundBrush"),
        })
        {
            // 4 이하이면 작은 글자를 읽기 어렵다
            Assert.True(Contrast(ColorOf(resources, text), ColorOf(resources, background)) > 4, $"{text} / {background}");
        }
    }

    [Theory]
    [InlineData("gray", "#FF3F4042")]
    [InlineData("darkGray", "#FF313131")]
    public void 원의_가운데는_창_바탕과_같은_색이다(string id, string expected)
    {
        var resources = new ThemeResources(Theme.Find(id));

        Assert.Equal(expected, ColorOf(resources, "Theme.Center").ToString());
        Assert.Equal(expected, ColorOf(resources, "ApplicationBackgroundBrush").ToString());
    }

    private static Color ColorOf(ResourceDictionary resources, string key) => ((SolidColorBrush)resources[key]).Color;

    private static double Contrast(Color a, Color b)
    {
        var (light, dark) = (Math.Max(Luminance(a), Luminance(b)), Math.Min(Luminance(a), Luminance(b)));
        return (light + 0.05) / (dark + 0.05);
    }

    // WCAG의 상대 밝기. ScR 등은 감마를 뺀 값이다
    private static double Luminance(Color color) => 0.2126 * color.ScR + 0.7152 * color.ScG + 0.0722 * color.ScB;
}

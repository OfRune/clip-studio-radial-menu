using System.Windows.Markup;

namespace PaletteNudge.Strings;

/// <summary>XAML에서 화면 문구를 쓴다. 예: <c>Content="{s:Ui slot.clear}"</c></summary>
[MarkupExtensionReturnType(typeof(string))]
public sealed class UiExtension(string key) : MarkupExtension
{
    public string Key { get; } = key;

    public override object ProvideValue(IServiceProvider serviceProvider) => Ui.Get(Key);
}

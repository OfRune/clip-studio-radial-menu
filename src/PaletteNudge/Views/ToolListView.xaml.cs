using System.Windows;
using System.Windows.Controls;
using PaletteNudge.Tools;

namespace PaletteNudge.Views;

/// <summary>슬롯 영역 오른쪽의 도구 목록과 검색. 고른 서브툴은 이벤트로 창에 알린다.</summary>
public partial class ToolListView : UserControl
{
    public ToolListView() => InitializeComponent();

    /// <summary>목록에서 고른 항목이 바뀌었다. 고른 것이 없으면 null.</summary>
    internal event Action<ToolTreeItem?>? Selected;

    private void OnToolSelected(object sender, RoutedPropertyChangedEventArgs<object> e) => Selected?.Invoke(e.NewValue as ToolTreeItem);
}

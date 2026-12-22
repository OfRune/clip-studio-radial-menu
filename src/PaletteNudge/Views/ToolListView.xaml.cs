using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using PaletteNudge.Tools;

namespace PaletteNudge.Views;

/// <summary>서브툴 고르기 목록의 도구 목록과 검색. 고른 줄은 이벤트로 창에 알린다.</summary>
public partial class ToolListView : UserControl
{
    public ToolListView() => InitializeComponent();

    /// <summary>목록에서 고른 항목이 바뀌었다. 고른 것이 없으면 null.</summary>
    internal event Action<ToolTreeItem?>? Selected;

    /// <summary>고른 줄을 두 번 눌렀다.</summary>
    internal event Action? Confirmed;

    private void OnToolDoubleClick(object sender, MouseButtonEventArgs e)
    {
        // 펼침 단추나 빈 곳이 아니라 줄을 두 번 눌렀을 때만 연결한다
        if (ItemsControl.ContainerFromElement(ToolTree, (DependencyObject)e.OriginalSource) is TreeViewItem { IsSelected: true })
        {
            e.Handled = true;
            Confirmed?.Invoke();
        }
    }

    private void OnToolSelected(object sender, RoutedPropertyChangedEventArgs<object> e) => Selected?.Invoke(e.NewValue as ToolTreeItem);
}

using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using PaletteNudge.Logging;
using PaletteNudge.Settings;
using PaletteNudge.Slots;
using PaletteNudge.Views;

namespace PaletteNudge.Tests.Views;

/// <summary>슬롯 영역의 줄 배치(ui-ux FR-042~044).</summary>
public class SlotListViewTests
{
    [Fact]
    public void 연결_상태와_안내는_버튼_줄_아래에_넓게_보여_한_줄에_들어간다()
    {
        Exception? error = null;
        var thread = new Thread(() =>
        {
            error = Record.Exception(() =>
            {
                var slots = new SlotListViewModel(new SlotSettings?[SlotListViewModel.SlotCount], NullLog.Instance);
                var view = new SlotListView { DataContext = slots };
                var window = new Window { Content = new ScrollViewer { Content = view }, Width = 840, Height = 640, ShowActivated = false };
                window.Show();
                Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);

                var hint = TextBlocks(view).First(block => block.Text == slots.Slots[0].HintText && block.Text != "");
                var line = TextBlocks(view).First(block => block.Text == slots.Slots[0].LinkText);

                Assert.True(hint.ActualWidth > 400, $"안내 너비 {hint.ActualWidth}");
                Assert.True(line.ActualHeight < 2 * line.FontSize * line.FontFamily.LineSpacing, $"연결 줄 높이 {line.ActualHeight}");
                window.Close();
            });
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (error is not null)
        {
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Throw(error);
        }
    }

    private static IEnumerable<TextBlock> TextBlocks(DependencyObject node)
    {
        if (node is TextBlock block)
        {
            yield return block;
        }

        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(node); index++)
        {
            foreach (var child in TextBlocks(VisualTreeHelper.GetChild(node, index)))
            {
                yield return child;
            }
        }
    }
}

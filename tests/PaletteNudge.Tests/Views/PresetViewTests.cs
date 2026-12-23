using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using PaletteNudge.Logging;
using PaletteNudge.Presets;
using PaletteNudge.Settings;
using PaletteNudge.Slots;
using PaletteNudge.Views;

namespace PaletteNudge.Tests.Views;

/// <summary>세트 탭(preset FR-011~013).</summary>
public class PresetViewTests
{
    [Fact]
    public void 새_세트가_골라지고_줄을_고르면_전환하며_이름을_바꾸거나_지워도_지금_세트가_골라져_있다()
    {
        Exception? error = null;
        var thread = new Thread(() =>
        {
            error = Record.Exception(() =>
            {
                var slots = new SlotListViewModel(new SlotSettings?[SlotListViewModel.SlotCount], NullLog.Instance);
                var presets = new PresetListViewModel([new PresetSettings { Name = "A" }], "A", slots, _ => true);
                var view = new PresetView { DataContext = presets };
                var window = new Window { Content = view, ShowActivated = false };
                window.Show();
                Assert.False(view.DeleteButton.IsEnabled);

                Click(view.AddButton);
                Assert.Equal((1, "세트 1", true), (view.List.SelectedIndex, view.NameBox.Text, view.DeleteButton.IsEnabled));
                view.NameBox.Text = "선화";
                Click(view.RenameButton);
                Assert.Equal(["A", "선화"], presets.Names);
                Assert.Equal(1, view.List.SelectedIndex);

                view.List.SelectedIndex = 0;
                Idle();
                Assert.Equal(("A", "A"), (presets.ActiveName, view.NameBox.Text));

                // 트레이 메뉴처럼 이 화면 밖에서 전환해도 목록과 이름 칸이 따라간다
                presets.Apply("선화");
                Idle();
                Assert.Equal((1, "선화"), (view.List.SelectedIndex, view.NameBox.Text));
                presets.Apply("A");
                Idle();
                Assert.Same(presets.Current, view.List.SelectedItem);
                Click(view.DeleteButton);

                Assert.Equal("선화", Assert.Single(presets.Saved).Name);
                Assert.Same(presets.Current, view.List.SelectedItem);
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

    private static void Click(ButtonBase button)
    {
        button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        Idle();
    }

    private static void Idle() => Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
}

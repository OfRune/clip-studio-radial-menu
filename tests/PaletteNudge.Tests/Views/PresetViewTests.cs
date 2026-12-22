using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using PaletteNudge.Logging;
using PaletteNudge.Presets;
using PaletteNudge.Settings;
using PaletteNudge.Slots;
using PaletteNudge.Views;

namespace PaletteNudge.Tests.Views;

/// <summary>프리셋 탭(preset FR-011~013).</summary>
public class PresetViewTests
{
    [Fact]
    public void 이름을_적고_저장하면_목록에_보이고_고른_줄은_이름을_바꿔도_고른_채로_남는다()
    {
        Exception? error = null;
        var thread = new Thread(() =>
        {
            error = Record.Exception(() =>
            {
                var slots = new SlotListViewModel(new SlotSettings?[SlotListViewModel.SlotCount], NullLog.Instance);
                var presets = new PresetListViewModel([], null, slots, _ => true);
                var view = new PresetView { DataContext = presets };
                var window = new Window { Content = view, ShowActivated = false };
                window.Show();
                Assert.False(view.ApplyButton.IsEnabled);

                view.NameBox.Text = "스케치";
                Click(view.SaveButton);
                Assert.Single(view.List.Items);
                view.List.SelectedIndex = 0;
                Idle();
                Assert.True(view.ApplyButton.IsEnabled);
                view.NameBox.Text = "선화";
                Click(view.RenameButton);

                Assert.Equal("선화", Assert.Single(presets.Saved).Name);
                Assert.Equal(0, view.List.SelectedIndex);
                Click(view.DeleteButton);
                Assert.Empty(view.List.Items);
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

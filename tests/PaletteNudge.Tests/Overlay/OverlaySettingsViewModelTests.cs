using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using PaletteNudge.Overlay;
using PaletteNudge.Settings;
using PaletteNudge.Views;

namespace PaletteNudge.Tests.Overlay;

/// <summary>설정 창의 오버레이 영역(ui-ux FR-045).</summary>
public class OverlaySettingsViewModelTests
{
    [Fact]
    public void 켜기_크기_불투명도를_바꾸면_바로_알리고_같은_값이면_알리지_않는다()
    {
        var area = new OverlaySettingsViewModel(new OverlaySettings());
        var changes = new List<OverlaySettings>();
        area.Changed += changes.Add;

        area.IsEnabled = false;
        area.IsLarge = true;
        area.IsNormal = false;
        area.Opacity = 60;
        area.Opacity = 60;

        Assert.Equal(3, changes.Count);
        Assert.Equal(new OverlaySettings { Enabled = false, Size = "large", Opacity = 60 }, changes[^1]);
        Assert.Equal((false, false, true, "60%"), (area.IsSmall, area.IsNormal, area.IsLarge, area.OpacityText));
    }

    [Theory]
    [InlineData(10, 30)]
    [InlineData(120, 100)]
    public void 불투명도는_30에서_100으로_맞춘다(int value, int expected)
    {
        var area = new OverlaySettingsViewModel(new OverlaySettings { Opacity = 70 });

        area.Opacity = value;

        Assert.Equal(expected, area.Opacity);
    }

    [Fact]
    public void 옮긴_위치가_있을_때만_초기화할_수_있고_초기화하면_위치를_지운다()
    {
        var area = new OverlaySettingsViewModel(new OverlaySettings());
        Assert.False(area.CanResetPosition);
        OverlaySettings? changed = null;
        area.Changed += settings => changed = settings;

        area.Use(new OverlaySettings { Position = new OverlayPosition("M", 1, 2) });
        Assert.Null(changed);
        Assert.True(area.CanResetPosition);
        area.ResetPosition();

        Assert.Null(changed?.Position);
        Assert.False(area.CanResetPosition);
    }

    [Fact]
    public void 모르는_크기_값은_보통으로_보인다() =>
        Assert.True(new OverlaySettingsViewModel(new OverlaySettings { Size = "huge" }).IsNormal);

    [Fact]
    public void 화면의_칸을_바꾸면_설정이_바뀐다()
    {
        Exception? error = null;
        var thread = new Thread(() =>
        {
            error = Record.Exception(() =>
            {
                var area = new OverlaySettingsViewModel(new OverlaySettings());
                OverlaySettings? changed = null;
                area.Changed += settings => changed = settings;
                var view = new OverlaySettingsView { DataContext = area };
                var window = new Window { Content = view, ShowActivated = false };
                window.Show();

                view.EnabledBox.IsChecked = false;
                view.SmallButton.IsChecked = true;
                view.OpacitySlider.Value = 45;
                Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);

                Assert.Equal(new OverlaySettings { Enabled = false, Size = "small", Opacity = 45 }, changed);
                Assert.False(view.ResetPositionButton.IsEnabled);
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
}

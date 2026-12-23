using System.Windows.Forms;
using PaletteNudge.Overlay;
using PaletteNudge.Presets;
using PaletteNudge.Strings;

namespace PaletteNudge.Shell;

/// <summary>
/// 트레이 아이콘과 메뉴(FR-020). 아이콘을 누르거나 "설정 열기"를 고르면 설정 창을 열고, "종료"를 고르면 앱을 끝낸다.
/// "프리셋"을 펼치면 저장된 프리셋 목록이 보이고, 고르면 적용한다(preset FR-012). 적용 중인 프리셋에는 표시가 붙는다.
/// "오버레이 켜기/끄기"는 설정 창의 오버레이 영역과 같은 값을 바꾸고, 켜져 있으면 표시가 붙는다(mapping-overlay FR-009).
/// </summary>
internal sealed class TrayHost : IDisposable
{
    private readonly TrayStatusViewModel _status;
    private readonly ContextMenuStrip _menu = new();
    private readonly ToolStripMenuItem _presetMenu = new(Ui.Get("tray.preset"));
    private readonly NotifyIcon _icon;

    /// <param name="openSettings">설정 창을 연다.</param>
    /// <param name="exit">슬롯 키 등록을 풀고 앱을 끝낸다.</param>
    public TrayHost(TrayStatusViewModel status, PresetListViewModel presets, OverlaySettingsViewModel overlay, Action openSettings, Action exit)
    {
        _status = status;
        _menu.Items.Add(Ui.Get("tray.open"), null, (_, _) => openSettings());
        // 펼칠 때마다 지금 목록으로 채운다. 하위 메뉴가 비어 있으면 펼칠 화살표가 없어 빈 항목을 하나 둔다
        _presetMenu.DropDownItems.Add(new ToolStripMenuItem());
        _presetMenu.DropDownOpening += (_, _) => FillPresets(_presetMenu.DropDownItems, presets);
        _menu.Items.Add(_presetMenu);
        _menu.Items.Add(OverlayItem(overlay));
        _menu.Items.Add(new ToolStripSeparator());
        _menu.Items.Add(Ui.Get("tray.exit"), null, (_, _) => exit());
        _icon = new NotifyIcon { ContextMenuStrip = _menu };
        _icon.MouseClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Left)
            {
                openSettings();
            }
        };
        _status.Changed += OnStatusChanged;
        ShowStatus();
        _icon.Visible = true;
    }

    public void Dispose()
    {
        _status.Changed -= OnStatusChanged;
        _icon.Visible = false;
        _icon.Dispose();
        _menu.Dispose();
    }

    /// <summary>누르면 오버레이를 켜거나 끈다. 다른 곳에서 바꿔도 표시가 따라 바뀐다.</summary>
    internal static ToolStripMenuItem OverlayItem(OverlaySettingsViewModel overlay)
    {
        var item = new ToolStripMenuItem(Ui.Get("tray.overlay")) { Checked = overlay.IsEnabled };
        item.Click += (_, _) => overlay.IsEnabled = !overlay.IsEnabled;
        overlay.PropertyChanged += (_, _) => item.Checked = overlay.IsEnabled;
        return item;
    }

    /// <summary>프리셋 하위 메뉴를 지금 목록으로 채운다. 없으면 고를 수 없는 안내 한 줄.</summary>
    internal static void FillPresets(ToolStripItemCollection items, PresetListViewModel presets)
    {
        items.Clear();
        foreach (var name in presets.Names)
        {
            items.Add(new ToolStripMenuItem(name.Replace("&", "&&"), null, (_, _) => presets.Apply(name)) { Checked = name == presets.ActiveName });
        }

        if (items.Count == 0)
        {
            items.Add(new ToolStripMenuItem(Ui.Get("tray.presetEmpty")) { Enabled = false });
        }
    }

    private void OnStatusChanged(object? sender, EventArgs e) => ShowStatus();

    private void ShowStatus()
    {
        _icon.Icon = _status.Icon;
        _icon.Text = _status.Text;
    }
}

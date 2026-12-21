using System.Windows.Forms;
using PaletteNudge.Strings;

namespace PaletteNudge.Shell;

/// <summary>
/// 트레이 아이콘과 메뉴(FR-020). 아이콘을 누르거나 "설정 열기"를 고르면 설정 창을 열고, "종료"를 고르면 앱을 끝낸다.
/// 프리셋(FR-012)과 오버레이(FR-009)는 아직 없어서 메뉴에 자리만 두고 고를 수 없게 한다.
/// </summary>
internal sealed class TrayHost : IDisposable
{
    private readonly TrayStatusViewModel _status;
    private readonly ContextMenuStrip _menu = new();
    private readonly NotifyIcon _icon;

    /// <param name="openSettings">설정 창을 연다.</param>
    /// <param name="exit">슬롯 키 등록을 풀고 앱을 끝낸다.</param>
    public TrayHost(TrayStatusViewModel status, Action openSettings, Action exit)
    {
        _status = status;
        _menu.Items.Add(Ui.Get("tray.open"), null, (_, _) => openSettings());
        _menu.Items.Add(new ToolStripMenuItem(Ui.Get("tray.preset")) { Enabled = false });
        _menu.Items.Add(new ToolStripMenuItem(Ui.Get("tray.overlay")) { Enabled = false });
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

    private void OnStatusChanged(object? sender, EventArgs e) => ShowStatus();

    private void ShowStatus()
    {
        _icon.Icon = _status.Icon;
        _icon.Text = _status.Text;
    }
}

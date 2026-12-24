using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using PaletteNudge.Notify;
using PaletteNudge.Strings;

namespace PaletteNudge;

internal static class FolderOpener
{
    /// <summary>폴더를 탐색기로 연다. 없으면 만들고, 열지 못하면 위치를 알린다.</summary>
    public static void Open(Window owner, string folder, NoticeService notices)
    {
        try
        {
            Directory.CreateDirectory(folder);
            Process.Start(new ProcessStartInfo(folder) { UseShellExecute = true })?.Dispose();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or Win32Exception)
        {
            notices.Alert(owner, Ui.Format("app.openFolderFailed", folder, error.Message));
        }
    }
}

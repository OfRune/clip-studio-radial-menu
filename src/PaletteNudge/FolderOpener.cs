using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows;

namespace PaletteNudge;

internal static class FolderOpener
{
    /// <summary>폴더를 탐색기로 연다. 없으면 만들고, 열지 못하면 위치를 알린다.</summary>
    public static void Open(Window owner, string folder)
    {
        try
        {
            Directory.CreateDirectory(folder);
            Process.Start(new ProcessStartInfo(folder) { UseShellExecute = true })?.Dispose();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or Win32Exception)
        {
            MessageBox.Show(owner, $"폴더를 열지 못했습니다.\n{folder}\n{error.Message}", owner.Title);
        }
    }
}

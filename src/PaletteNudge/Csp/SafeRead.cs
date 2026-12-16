using System.ComponentModel;
using System.IO;
using System.Security;

namespace PaletteNudge.Csp;

/// <summary>한 곳을 읽지 못해도 나머지를 계속 찾기 위한 도우미.</summary>
internal static class SafeRead
{
    public static List<T> OrEmpty<T>(Func<IEnumerable<T>> source)
    {
        try
        {
            return source().ToList();
        }
        catch (Exception e) when (IsFailure(e))
        {
            return [];
        }
    }

    public static bool IsFailure(Exception e) =>
        e is IOException or UnauthorizedAccessException or SecurityException or Win32Exception;
}

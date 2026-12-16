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

    // InvalidOperationException은 프로세스 목록을 읽지 못할 때, ArgumentException은 레지스트리에 잘못된 경로가 적혀 있을 때 난다
    public static bool IsFailure(Exception e) =>
        e is IOException or UnauthorizedAccessException or SecurityException or Win32Exception
            or InvalidOperationException or ArgumentException;
}

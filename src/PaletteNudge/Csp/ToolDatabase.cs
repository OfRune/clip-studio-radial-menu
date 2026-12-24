using System.IO;
using Microsoft.Data.Sqlite;

namespace PaletteNudge.Csp;

/// <summary>CSP의 도구 파일(SQLite)을 바꾸지 않고 읽는다(FR-026).</summary>
internal static class ToolDatabase
{
    /// <summary>원본을 읽기 전용으로 열어 읽는다. CSP가 저장하는 중이라 읽지 못하면 임시 폴더에 복사해서 읽는다.</summary>
    /// <exception cref="Exception"><see cref="IsFailure"/>가 참인 예외. 복사본도 읽지 못했다.</exception>
    public static T Read<T>(string path, Func<SqliteConnection, T> read)
    {
        try
        {
            return ReadFile(path, read);
        }
        catch (Exception e) when (IsFailure(e))
        {
            return ReadCopy(path, read);
        }
    }

    public static bool IsFailure(Exception e) => e is SqliteException || SafeRead.IsFailure(e);

    private static T ReadFile<T>(string path, Func<SqliteConnection, T> read)
    {
        // 연결을 재사용하면 파일이 계속 열려 있어 CSP의 저장을 막을 수 있다
        var options = new SqliteConnectionStringBuilder
        {
            DataSource = path,
            Mode = SqliteOpenMode.ReadOnly,
            Pooling = false,
            DefaultTimeout = 1,
        };
        using var connection = new SqliteConnection(options.ToString());
        connection.Open();
        return read(connection);
    }

    private static T ReadCopy<T>(string path, Func<SqliteConnection, T> read)
    {
        string? folder = null;
        try
        {
            using var source = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            folder = Directory.CreateTempSubdirectory("paletteNudge-").FullName;
            var copy = Path.Combine(folder, Path.GetFileName(path));
            using (var target = File.Create(copy))
            {
                source.CopyTo(target);
            }

            return ReadFile(copy, read);
        }
        finally
        {
            DeleteFolder(folder);
        }
    }

    private static void DeleteFolder(string? folder)
    {
        try
        {
            if (folder is not null)
            {
                Directory.Delete(folder, recursive: true);
            }
        }
        catch (Exception e) when (SafeRead.IsFailure(e))
        {
            // 임시 폴더라서 지우지 못해도 읽은 결과에는 영향이 없다
        }
    }
}

using System.IO;
using Microsoft.Data.Sqlite;

namespace PaletteNudge.Csp;

/// <summary>도구 파일(EditImageTool.todb)에 앱이 읽는 표와 열이 있는지 확인한다(FR-017).</summary>
internal static class ToolFileInspector
{
    private const int SqliteNotADatabase = 26;

    private static readonly string[] RequiredNodeColumns =
        ["NodeUuid", "NodeNextUuid", "NodeFirstChildUuid", "NodeShortCutKey", "NodeName", "NodeHidden"];

    public static ToolFileState Inspect(string path) => TryInspect(path) ?? InspectCopy(path);

    // CSP가 저장하는 중이면 원본을 열지 못할 수 있어, 그때는 임시 폴더에 복사해서 읽는다
    private static ToolFileState InspectCopy(string path)
    {
        string? folder = null;
        try
        {
            folder = Directory.CreateTempSubdirectory("paletteNudge-").FullName;
            var copy = Path.Combine(folder, Path.GetFileName(path));
            using (var source = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var target = File.Create(copy))
            {
                source.CopyTo(target);
            }

            return TryInspect(copy) ?? ToolFileState.Unreadable;
        }
        catch (Exception e) when (SafeRead.IsFailure(e))
        {
            return ToolFileState.Unreadable;
        }
        finally
        {
            DeleteFolder(folder);
        }
    }

    /// <summary>열지 못하면 null.</summary>
    private static ToolFileState? TryInspect(string path)
    {
        try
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
            using var command = connection.CreateCommand();
            command.CommandText = "SELECT name FROM pragma_table_info('Node')";
            using var reader = command.ExecuteReader();
            var columns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            while (reader.Read())
            {
                columns.Add(reader.GetString(0));
            }

            return columns.IsSupersetOf(RequiredNodeColumns) ? ToolFileState.Supported : ToolFileState.Unsupported;
        }
        catch (SqliteException e)
        {
            return e.SqliteErrorCode == SqliteNotADatabase ? ToolFileState.Unsupported : null;
        }
        catch (Exception e) when (SafeRead.IsFailure(e))
        {
            return null;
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
            // 임시 폴더라서 지우지 못해도 감지 결과에는 영향이 없다
        }
    }
}

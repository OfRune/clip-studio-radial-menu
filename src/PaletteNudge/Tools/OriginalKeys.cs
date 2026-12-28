using System.IO;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Data.Sqlite;
using PaletteNudge.Csp;
using PaletteNudge.Logging;

namespace PaletteNudge.Tools;

/// <summary>
/// 앱이 CSP 설정 폴더를 처음 찾았을 때의 단축키 파일을 CSP 버전 구분마다 한 번만 보관한다(settings-storage FR-015).
/// 1.x와 5.x는 같은 설정 폴더를 쓰므로, 나누지 않으면 5.x의 단축키를 1.x의 값으로 되돌리게 된다.
/// 보관한 뒤에는 덮어쓰지 않는다. CSP 폴더에는 쓰지 않는다.
/// </summary>
/// <param name="backupRoot">백업을 모아 둘 폴더.</param>
internal sealed class OriginalKeys(string backupRoot, ILog log)
{
    /// <summary>도구 정보를 읽을 때와 고칠 때 다른 스레드에서 함께 부를 수 있다.</summary>
    private static readonly Lock Gate = new();

    private const string Prefix = "Original-";

    /// <summary>지금 도구 파일과 버전 구분이 같은, 보관한 도구 파일의 경로. 보관하지 않았으면 null.</summary>
    /// <param name="settingsFolder">CSP 설정 폴더.</param>
    /// <exception cref="Exception"><see cref="ToolDatabase.IsFailure"/>가 참인 예외. 버전 구분을 읽지 못했다.</exception>
    public string? FindToolFile(string settingsFolder) =>
        FindFolder(settingsFolder, ReadVersionGroup(CspSettingsFolder.ToolFilePathIn(settingsFolder))) is { } folder ? ToolFileIn(folder) : null;

    /// <summary>도구 파일과 함께 보관한 메뉴 단축키 파일의 경로. 보관하지 않았으면 null.</summary>
    /// <param name="settingsFolder">CSP 설정 폴더.</param>
    /// <exception cref="Exception"><see cref="ToolDatabase.IsFailure"/>가 참인 예외. 버전 구분을 읽지 못했다.</exception>
    public string? FindMenuFile(string settingsFolder)
    {
        var path = FindToolFile(settingsFolder) is { } toolFile
            ? Path.Combine(Path.GetDirectoryName(toolFile)!, Path.GetFileName(CspSettingsFolder.MenuShortcutPathIn(settingsFolder)))
            : null;
        return File.Exists(path) ? path : null;
    }

    /// <summary>아직 보관하지 않았으면 지금 파일을 보관한다. 앱이 이미 고친 적이 있으면 도구 파일은 가장 오래된 백업을 쓴다.</summary>
    /// <returns>보관되어 있으면 true. 읽을 수 없는 파일은 보관하지 않고 false이며, 다음에 다시 부르면 된다.</returns>
    public bool Keep(string settingsFolder)
    {
        lock (Gate)
        {
            // 도중에 꺼져도 반쯤 복사한 폴더를 보관본으로 보지 않게, 다 확인한 뒤에 이름을 바꾼다
            var temporary = Path.Combine(backupRoot, "tmp-" + Path.GetFileName(FolderOf(settingsFolder)));
            try
            {
                var versionGroup = ReadVersionGroup(CspSettingsFolder.ToolFilePathIn(settingsFolder));
                if (FindFolder(settingsFolder, versionGroup) is not null)
                {
                    return true;
                }

                var target = FolderOf(settingsFolder, versionGroup);
                DeleteIfExists(temporary);
                var oldest = FindOldestBackup(versionGroup);
                Directory.CreateDirectory(temporary);
                var toolCopy = CopyInto(temporary, oldest ?? CspSettingsFolder.ToolFilePathIn(settingsFolder));
                CheckToolFile(toolCopy);
                if (ReadVersionGroup(toolCopy) != versionGroup)
                {
                    throw new IOException("보관하는 동안 도구 파일의 버전이 바뀌었습니다");
                }

                MenuShortcutReader.ReadAll(CopyInto(temporary, CspSettingsFolder.MenuShortcutPathIn(settingsFolder)));
                Directory.Move(temporary, target);
                log.Write("setup", new { step = "original", folder = target, from = oldest });
                return true;
            }
            catch (Exception e)
            {
                // 보관하지 못해도 다른 기능은 쓸 수 있어야 한다. CSP 파일을 고치는 쪽은 결과를 보고 멈춘다
                log.WriteError("OriginalKeys.Keep", e);
                TryDelete(temporary);
                return false;
            }
        }
    }

    /// <summary>버전 구분이 같은 보관본의 폴더. 없으면 null.</summary>
    private string? FindFolder(string settingsFolder, string versionGroup)
    {
        var folder = FolderOf(settingsFolder, versionGroup);
        if (File.Exists(ToolFileIn(folder)))
        {
            return folder;
        }

        // 버전을 나누지 않던 앱(0.0.2까지)이 보관한 폴더
        var unversioned = FolderOf(settingsFolder);
        return File.Exists(ToolFileIn(unversioned)) && ReadVersionGroup(ToolFileIn(unversioned)) == versionGroup ? unversioned : null;
    }

    private static string ToolFileIn(string folder) => Path.Combine(folder, Path.GetFileName(CspSettingsFolder.ToolFilePathIn("")));

    /// <summary>
    /// 도구 파일을 저장한 CSP의 버전 구분. 새 CSP를 설치하고 아직 실행하지 않았을 수 있어 실행 파일의 버전으로 정하지 않는다.
    /// 138(1.13.2)과 146(5.2.2)은 실제 파일로 확인했고 나머지 경계는 추정이다.
    /// </summary>
    private static string ReadVersionGroup(string toolFile) => ToolDatabase.Read(toolFile, ReadFileVersion) switch
    {
        null or <= 138 => "v1",
        <= 144 => "v2-4",
        _ => "v5",
    };

    /// <returns>버전이 적혀 있지 않으면 null.</returns>
    private static long? ReadFileVersion(SqliteConnection connection)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT * FROM Manager LIMIT 1";
        using var reader = command.ExecuteReader();
        var column = Enumerable.Range(0, reader.FieldCount)
            .FirstOrDefault(index => reader.GetName(index).Equals("Version", StringComparison.OrdinalIgnoreCase), -1);
        return column >= 0 && reader.Read() ? reader.GetValue(column) as long? : null;
    }

    private string FolderOf(string settingsFolder, string versionGroup) => $"{FolderOf(settingsFolder)}-{versionGroup}";

    /// <summary>CSP 설정 폴더가 여럿이면 섞이지 않게 폴더마다 따로 둔다.</summary>
    private string FolderOf(string settingsFolder)
    {
        var path = Path.TrimEndingDirectorySeparator(Path.GetFullPath(settingsFolder)).ToUpperInvariant();
        return Path.Combine(backupRoot, Prefix + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(path)))[..12]);
    }

    /// <summary>
    /// 보관 기능이 없던 버전에서 앱이 고치기 전에 만든 가장 오래된 백업의 도구 파일. 없으면 null.
    /// 백업에는 어느 설정 폴더의 것인지 적혀 있지 않아, 처음 보관하는 폴더에만 쓴다. 버전 구분이 다른 백업도 쓰지 않는다.
    /// </summary>
    private string? FindOldestBackup(string versionGroup)
    {
        if (!Directory.Exists(backupRoot) || Directory.EnumerateDirectories(backupRoot, Prefix + "*").Any())
        {
            return null;
        }

        return Directory.EnumerateDirectories(backupRoot, ToolWriter.BackupPrefix + "*")
            .Order(StringComparer.Ordinal)
            .Select(ToolFileIn)
            .FirstOrDefault(file => IsReadable(file) && ReadVersionGroup(file) == versionGroup);
    }

    private static bool IsReadable(string toolFile)
    {
        try
        {
            CheckToolFile(toolFile);
            return true;
        }
        catch (Exception e) when (ToolDatabase.IsFailure(e) || e is InvalidDataException)
        {
            return false;
        }
    }

    /// <summary>파일이 손상되었거나 도구 목록을 읽을 수 없으면 예외를 낸다.</summary>
    private static void CheckToolFile(string path)
    {
        ToolFileSnapshot.Read(path);
        ToolReader.Read(path);
    }

    private static string CopyInto(string folder, string file)
    {
        // CSP가 저장하는 중이거나 저장을 마치지 못한 파일은 복사본만으로 읽을 수 없다
        if (File.Exists(ToolWriter.JournalOf(file)))
        {
            throw new IOException("CSP가 저장을 마치지 못한 파일입니다");
        }

        var copy = Path.Combine(folder, Path.GetFileName(file));
        File.Copy(file, copy);
        return ToolWriter.HasSameContent(file, copy) ? copy : throw new IOException("복사하는 동안 파일이 바뀌었습니다");
    }

    private static void DeleteIfExists(string folder)
    {
        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    private static void TryDelete(string folder)
    {
        try
        {
            DeleteIfExists(folder);
        }
        catch (Exception e) when (SafeRead.IsFailure(e))
        {
            // 다음에 보관할 때 다시 지운다
        }
    }
}

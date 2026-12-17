using System.Globalization;
using System.IO;
using Microsoft.Data.Sqlite;
using PaletteNudge.Csp;
using PaletteNudge.Logging;

namespace PaletteNudge.Tools;

internal enum ToolWriteStatus
{
    /// <summary>계획대로 고치고 확인까지 마쳤다.</summary>
    Applied,

    /// <summary>새로 지정할 키가 없어 아무것도 하지 않았다.</summary>
    NothingToChange,

    /// <summary>고칠 수 있는 상태가 아니라서 시작하지 않았다.</summary>
    Refused,

    /// <summary>확인한 뒤 CSP의 도구 정보가 바뀌어 고치지 않았다. 새 계획을 사용자가 다시 확인해야 한다.</summary>
    PlanChanged,

    /// <summary>고치지 못했고, 도구 파일은 고치기 전과 같다.</summary>
    Failed,

    /// <summary>고치다가 실패했고 되돌리지도 못했다. 사용자가 백업에서 복원해야 한다.</summary>
    RestoreFailed,
}

/// <param name="Reason">고치지 못한 이유. 고쳤으면 빈 문자열.</param>
/// <param name="BackupFolder">도구 폴더의 백업. 만들기 전에 끝났으면 null.</param>
internal sealed record ToolWriteResult(ToolWriteStatus Status, string Reason = "", string? BackupFolder = null);

/// <summary>
/// 계획한 기준 키를 CSP의 도구 파일에 적는다(FR-031). 이 앱에서 CSP 파일을 고치는 유일한 부품이다.
/// 도구 폴더를 백업하고 단축키 값만 고친 뒤 파일 전체를 비교해, 다른 값이 바뀌었으면 백업으로 되돌린다.
/// </summary>
/// <param name="backupRoot">백업을 모아 둘 폴더.</param>
internal sealed class ToolWriter(string backupRoot, Func<bool> isCspRunning, LogService log)
{
    private const string CspRunning = "CSP가 실행 중입니다. CSP를 완전히 종료해 주세요";

    private static readonly ToolWriteResult PlanChanged =
        new(ToolWriteStatus.PlanChanged, "확인한 뒤 CSP의 도구 정보가 바뀌어 고치지 않았습니다. 바뀐 계획을 다시 확인해 주세요");

    public static ToolWriter ForWindows(LogService log) => new(
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "paletteNudge", "backups"),
        CspProcess.IsRunning,
        log);

    /// <param name="install">찾은 CSP. 동작을 확인한 버전이 아니면 고치지 않는다.</param>
    /// <param name="settingsFolder">CSP 설정 폴더.</param>
    /// <param name="plan">사용자가 확인한 계획.</param>
    public ToolWriteResult Apply(CspInstall? install, string settingsFolder, BaseKeyPlan plan)
    {
        var changes = plan.Items
            .Where(item => item.IsChange)
            .Select(item => new Change(item.Base!.SubTool.Uuid, item.Base.Key.CspValue))
            .ToList();
        log.Write("setup", new
        {
            step = "plan",
            problem = plan.Problem,
            changes = plan.Items.Where(item => item.IsChange).Select(item => new
            {
                group = item.Group.Name,
                subTool = item.Base!.SubTool.Name,
                uuid = item.Base.SubTool.Uuid,
                key = item.Base.Key.Name,
                replaced = item.ReplacedKey,
            }).ToList(),
        });

        var result = Apply(install, settingsFolder, plan, changes);
        log.Write("setup", new { step = "result", status = result.Status.ToString(), backup = result.BackupFolder });
        return result;
    }

    private ToolWriteResult Apply(CspInstall? install, string settingsFolder, BaseKeyPlan plan, List<Change> changes)
    {
        var toolFile = CspSettingsFolder.ToolFilePathIn(settingsFolder);
        var refusal = FindRefusal(install, toolFile, plan);
        if (refusal != "")
        {
            return new ToolWriteResult(ToolWriteStatus.Refused, refusal);
        }

        try
        {
            var current = PlanAgain(settingsFolder, plan);
            if (current.Problem != "")
            {
                return new ToolWriteResult(ToolWriteStatus.Refused, current.Problem);
            }

            if (!current.IsSameAs(plan))
            {
                return PlanChanged;
            }
        }
        catch (Exception e)
        {
            log.WriteError("ToolWriter.PlanAgain", e);
            return new ToolWriteResult(ToolWriteStatus.Refused, "CSP의 도구 정보나 메뉴 단축키를 읽지 못해 고치지 않았습니다");
        }

        if (changes.Count == 0)
        {
            return new ToolWriteResult(ToolWriteStatus.NothingToChange);
        }

        string backup;
        try
        {
            backup = BackUp(Path.GetDirectoryName(toolFile)!);
        }
        catch (Exception e)
        {
            log.WriteError("ToolWriter.BackUp", e);
            return new ToolWriteResult(ToolWriteStatus.Failed, "도구 폴더를 백업하지 못해 고치지 않았습니다");
        }

        var backupFile = Path.Combine(backup, Path.GetFileName(toolFile));
        string reason;
        var hasStartedWriting = false;
        try
        {
            var before = ToolFileSnapshot.Read(backupFile);
            if (isCspRunning())
            {
                return new ToolWriteResult(ToolWriteStatus.Failed, CspRunning, backup);
            }

            Dictionary<ToolFileCell, string?> expected;
            using (var connection = OpenForWriting(toolFile))
            using (var transaction = connection.BeginTransaction())
            {
                // 여기서부터는 다른 프로그램이 파일에 쓸 수 없다. 백업하는 동안 바뀐 것이 없을 때만 고친다
                if (!HasSameContent(toolFile, backupFile) || !PlanAgain(settingsFolder, plan).IsSameAs(plan))
                {
                    return PlanChanged with { BackupFolder = backup };
                }

                hasStartedWriting = true;
                expected = Write(connection, changes);
                transaction.Commit();
            }

            if (IsAsExpected(ToolFileSnapshot.Read(toolFile).DifferencesFrom(before), expected))
            {
                return new ToolWriteResult(ToolWriteStatus.Applied, BackupFolder: backup);
            }

            reason = "의도하지 않은 값이 바뀌어 고치기 전으로 되돌렸습니다";
            log.Write("error", new { call = "ToolWriter.Verify", code = "UnexpectedChange" });
        }
        catch (Exception e)
        {
            // 어떤 오류든 파일이 바뀐 채로 남지 않게 아래에서 확인하고 되돌린다
            reason = "도구 파일을 고치는 중 오류가 나서 고치지 않았습니다";
            log.WriteError("ToolWriter.Write", e);
            if (!hasStartedWriting)
            {
                // 파일이 백업과 달라도 다른 곳에서 바꾼 것이므로 되돌리지 않는다
                return new ToolWriteResult(ToolWriteStatus.Failed, reason, backup);
            }
        }

        return RestoreIfChanged(toolFile, backupFile)
            ? new ToolWriteResult(ToolWriteStatus.Failed, reason, backup)
            : new ToolWriteResult(
                ToolWriteStatus.RestoreFailed,
                "고치다가 실패했고 되돌리지도 못했습니다. CSP를 끄고 백업 폴더의 파일을 CSP의 Tool 폴더에 복사해 주세요",
                backup);
    }

    private string FindRefusal(CspInstall? install, string toolFile, BaseKeyPlan plan)
    {
        if (plan.Problem != "")
        {
            return plan.Problem;
        }

        if (install is not { IsVerifiedVersion: true })
        {
            return "동작을 확인한 CSP 버전(1.x)이 아니라서 고치지 않습니다";
        }

        if (isCspRunning())
        {
            return CspRunning;
        }

        if (ToolFileInspector.Inspect(toolFile) != ToolFileState.Supported)
        {
            return "지원하지 않는 구조이거나 읽을 수 없는 도구 파일이라서 고치지 않습니다";
        }

        // CSP가 저장을 마치지 못하고 꺼지면 남는 파일이다. 그대로 열면 SQLite가 다른 값까지 되돌린다
        return File.Exists(JournalOf(toolFile))
            ? "CSP가 도구 파일 저장을 마치지 못했습니다. CSP를 한 번 켰다가 종료한 뒤 다시 해 주세요"
            : "";
    }

    /// <summary>같은 그룹으로 지금 파일의 계획을 다시 계산한다. CSP는 끝날 때 파일을 저장하므로 확인한 때와 다를 수 있다.</summary>
    private static BaseKeyPlan PlanAgain(string settingsFolder, BaseKeyPlan plan) => BaseKeyPlanner.Plan(
        ToolReader.Read(CspSettingsFolder.ToolFilePathIn(settingsFolder)),
        MenuShortcutReader.Read(CspSettingsFolder.MenuShortcutPathIn(settingsFolder)),
        plan.Items.Select(item => item.Group.Uuid).ToHashSet());

    private string BackUp(string toolFolder)
    {
        var name = $"Tool-{DateTime.Now.ToString("yyyyMMdd-HHmmss-fff", CultureInfo.InvariantCulture)}";
        var backup = Path.Combine(backupRoot, name);
        Directory.CreateDirectory(backup);
        foreach (var file in Directory.EnumerateFiles(toolFolder, "*", SearchOption.AllDirectories))
        {
            var copy = Path.Combine(backup, Path.GetRelativePath(toolFolder, file));
            Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
            File.Copy(file, copy);
            if (!HasSameContent(file, copy))
            {
                throw new IOException("백업한 파일이 원본과 다릅니다");
            }
        }

        log.Write("setup", new { step = "backup", folder = backup });
        return backup;
    }

    private static SqliteConnection OpenForWriting(string toolFile)
    {
        var options = new SqliteConnectionStringBuilder
        {
            DataSource = toolFile,
            Mode = SqliteOpenMode.ReadWrite,
            Pooling = false,
            DefaultTimeout = 1,
        };
        var connection = new SqliteConnection(options.ToString());
        connection.Open();
        return connection;
    }

    /// <summary>단축키 값을 고치고, 바뀌어야 하는 칸과 값을 돌려준다.</summary>
    private static Dictionary<ToolFileCell, string?> Write(SqliteConnection connection, List<Change> changes)
    {
        var expected = new Dictionary<ToolFileCell, string?>();
        foreach (var change in changes)
        {
            using var find = connection.CreateCommand();
            find.CommandText = "SELECT MIN(rowid) FROM Node WHERE NodeUuid = $uuid HAVING COUNT(*) = 1";
            find.Parameters.AddWithValue("$uuid", Convert.FromHexString(change.Uuid));
            if (find.ExecuteScalar() is not long rowId)
            {
                throw new InvalidDataException("고칠 서브툴을 하나로 정할 수 없습니다");
            }

            using var update = connection.CreateCommand();
            update.CommandText = "UPDATE Node SET NodeShortCutKey = $key WHERE rowid = $rowId";
            update.Parameters.AddWithValue("$key", change.NewKey);
            update.Parameters.AddWithValue("$rowId", rowId);
            update.ExecuteNonQuery();
            expected[new ToolFileCell("Node", rowId, "NodeShortCutKey")] = ToolFileSnapshot.ToText((long)change.NewKey);
        }

        return expected;
    }

    private static bool IsAsExpected(Dictionary<ToolFileCell, string?> actual, Dictionary<ToolFileCell, string?> expected) =>
        actual.Count == expected.Count
        && expected.All(cell => actual.TryGetValue(cell.Key, out var value) && value == cell.Value);

    /// <summary>도구 파일이 백업과 다르면 되돌린다. 끝났을 때 백업과 같으면 true.</summary>
    private bool RestoreIfChanged(string toolFile, string backupFile)
    {
        var temporary = toolFile + ".paletteNudge-restore";
        try
        {
            if (HasSameContent(toolFile, backupFile) && !File.Exists(JournalOf(toolFile)))
            {
                return true;
            }

            // CSP가 켜진 동안 파일을 바꾸면 CSP가 가진 내용과 어긋난다
            if (isCspRunning())
            {
                return false;
            }

            // 복사하다 멈춰도 반쯤 쓴 파일이 남지 않게, 다 복사한 뒤에 바꾼다
            File.Copy(backupFile, temporary, overwrite: true);
            File.Move(temporary, toolFile, overwrite: true);
            File.Delete(JournalOf(toolFile));
            var restored = HasSameContent(toolFile, backupFile);
            log.Write("setup", new { step = "restore", ok = restored });
            return restored;
        }
        catch (Exception e)
        {
            log.WriteError("ToolWriter.Restore", e);
            return false;
        }
    }

    private static string JournalOf(string toolFile) => toolFile + "-journal";

    private static bool HasSameContent(string first, string second) =>
        ReadAll(first).AsSpan().SequenceEqual(ReadAll(second));

    /// <summary>고치려고 열어 둔 파일도 읽을 수 있게 공유를 허용한다.</summary>
    private static byte[] ReadAll(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        var content = new byte[stream.Length];
        stream.ReadExactly(content);
        return content;
    }

    private sealed record Change(string Uuid, int NewKey);
}

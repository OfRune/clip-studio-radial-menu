using System.Globalization;
using System.IO;
using Microsoft.Data.Sqlite;
using PaletteNudge.Csp;
using PaletteNudge.Logging;
using PaletteNudge.Strings;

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
/// 계획한 기준 키를 CSP의 도구 파일에 적거나(FR-031) 단축키를 처음 상태로 되돌린다(FR-015). 이 앱에서 CSP 파일을 고치는 유일한 부품이다.
/// 도구 폴더를 백업하고 단축키 값만 고친 뒤 파일 전체를 비교해, 다른 값이 바뀌었으면 백업으로 되돌린다.
/// </summary>
/// <param name="backupRoot">백업을 모아 둘 폴더.</param>
internal sealed class ToolWriter(string backupRoot, Func<bool> isCspRunning, ILog log)
{
    /// <summary>고치기 전 백업 폴더의 이름 앞부분. 뒤에 만든 시각이 붙는다.</summary>
    internal const string BackupPrefix = "Tool-";

    private readonly OriginalKeys _original = new(backupRoot, log);

    private static string CspRunning => Ui.Get("write.cspRunning");

    // 앱이 문구 파일을 읽은 뒤의 문구를 쓰도록 부를 때마다 만든다
    private static ToolWriteResult PlanChanged => new(ToolWriteStatus.PlanChanged, Ui.Get("write.planChanged"));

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
            colorKey = plan.ColorKey?.State.ToString(),
            colorShortcut = plan.ColorKey?.Shortcut?.DisplayName,
        });

        var menuChange = plan.ColorKey is { IsChange: true, Shortcut: { } shortcut } ? shortcut : null;
        return Apply(install, settingsFolder, plan.Problem, changes, menuChange, () =>
        {
            var current = PlanAgain(settingsFolder, plan);
            return (current.Problem, current.IsSameAs(plan));
        });
    }

    /// <summary>단축키를 앱이 처음 보관한 값으로 되돌린다(settings-storage FR-015). 단축키가 아닌 값은 바꾸지 않는다.</summary>
    /// <param name="install">찾은 CSP. 동작을 확인한 버전이 아니면 고치지 않는다.</param>
    /// <param name="settingsFolder">CSP 설정 폴더.</param>
    /// <param name="plan">사용자가 확인한 계획.</param>
    public ToolWriteResult Restore(CspInstall? install, string settingsFolder, KeyRestorePlan plan)
    {
        log.Write("setup", new { step = "restorePlan", problem = plan.Problem, changes = plan.Items, colorKey = plan.ColorKey?.DisplayName });
        return Apply(
            install,
            settingsFolder,
            plan.Problem,
            plan.Items.Select(item => new Change(item.Uuid, item.OriginalKey)).ToList(),
            plan.ColorKey is null ? null : ColorPickKey.Unassigned,
            () =>
            {
                var current = KeyRestorePlan.Create(_original, settingsFolder);
                return (current.Problem, current.IsSameAs(plan));
            });
    }

    private ToolWriteResult Apply(
        CspInstall? install,
        string settingsFolder,
        string problem,
        List<Change> changes,
        MenuShortcut? menuChange,
        Func<(string Problem, bool IsSame)> planAgain)
    {
        var result = Write(install, settingsFolder, problem, changes, menuChange, planAgain);
        log.Write("setup", new { step = "result", status = result.Status.ToString(), backup = result.BackupFolder });
        return result;
    }

    /// <param name="problem">계획의 문제. 없으면 빈 문자열.</param>
    /// <param name="menuChange">메뉴 명령 하나에 적을 단축키. 메뉴 단축키를 바꾸지 않으면 null.</param>
    /// <param name="planAgain">지금 파일로 계획을 다시 세워, 그 문제와 확인한 계획과 같은지를 돌려준다.</param>
    private ToolWriteResult Write(
        CspInstall? install,
        string settingsFolder,
        string problem,
        List<Change> changes,
        MenuShortcut? menuChange,
        Func<(string Problem, bool IsSame)> planAgain)
    {
        var toolFile = CspSettingsFolder.ToolFilePathIn(settingsFolder);
        var menuFile = menuChange is null ? null : CspSettingsFolder.MenuShortcutPathIn(settingsFolder);
        var refusal = FindRefusal(install, toolFile, menuFile, problem);
        if (refusal != "")
        {
            return new ToolWriteResult(ToolWriteStatus.Refused, refusal);
        }

        try
        {
            var (currentProblem, isSame) = planAgain();
            if (currentProblem != "")
            {
                return new ToolWriteResult(ToolWriteStatus.Refused, currentProblem);
            }

            if (!isSame)
            {
                return PlanChanged;
            }
        }
        catch (Exception e)
        {
            log.WriteError("ToolWriter.PlanAgain", e);
            return new ToolWriteResult(ToolWriteStatus.Refused, Ui.Get("setup.readFailed"));
        }

        if (changes.Count == 0 && menuChange is null)
        {
            return new ToolWriteResult(ToolWriteStatus.NothingToChange);
        }

        // 처음 상태를 보관하기 전에는 고치지 않는다. 고친 뒤에는 처음 값을 알 수 없다
        if (!_original.Keep(settingsFolder))
        {
            return new ToolWriteResult(ToolWriteStatus.Failed, Ui.Get("write.backupFailed"));
        }

        string backup;
        try
        {
            backup = BackUp(Path.GetDirectoryName(toolFile)!, menuFile);
        }
        catch (Exception e)
        {
            log.WriteError("ToolWriter.BackUp", e);
            return new ToolWriteResult(ToolWriteStatus.Failed, Ui.Get("write.backupFailed"));
        }

        var edits = new List<FileEdit>();
        if (changes.Count > 0)
        {
            edits.Add(new FileEdit(toolFile, Path.Combine(backup, Path.GetFileName(toolFile)), connection => Write(connection, changes)));
        }

        if (menuChange is not null)
        {
            edits.Add(new FileEdit(menuFile!, MenuBackupIn(backup, menuFile!), connection => Write(connection, menuChange)));
        }

        string reason;
        var hasStartedWriting = false;
        try
        {
            var before = edits.Select(edit => ToolFileSnapshot.Read(edit.BackupPath)).ToList();
            if (isCspRunning())
            {
                return new ToolWriteResult(ToolWriteStatus.Failed, CspRunning, backup);
            }

            List<Dictionary<ToolFileCell, string?>> expected;
            using (var files = new OpenFiles(edits))
            {
                // 여기서부터는 다른 프로그램이 파일에 쓸 수 없다. 백업하는 동안 바뀐 것이 없을 때만 고친다
                if (!edits.All(edit => HasSameContent(edit.Path, edit.BackupPath)) || !planAgain().IsSame)
                {
                    return PlanChanged with { BackupFolder = backup };
                }

                hasStartedWriting = true;
                expected = files.Write();
            }

            if (edits.Select((edit, index) =>
                IsAsExpected(ToolFileSnapshot.Read(edit.Path).DifferencesFrom(before[index]), expected[index])).All(isExpected => isExpected))
            {
                return new ToolWriteResult(ToolWriteStatus.Applied, BackupFolder: backup);
            }

            reason = Ui.Get("write.restored");
            log.Write("error", new { call = "ToolWriter.Verify", code = "UnexpectedChange" });
        }
        catch (Exception e)
        {
            // 어떤 오류든 파일이 바뀐 채로 남지 않게 아래에서 확인하고 되돌린다
            reason = Ui.Get("write.failed");
            log.WriteError("ToolWriter.Write", e);
            if (!hasStartedWriting)
            {
                // 파일이 백업과 달라도 다른 곳에서 바꾼 것이므로 되돌리지 않는다
                return new ToolWriteResult(ToolWriteStatus.Failed, reason, backup);
            }
        }

        // 한 파일을 되돌리지 못해도 나머지는 되돌린다
        return edits.Select(edit => RestoreIfChanged(edit.Path, edit.BackupPath)).ToList().TrueForAll(isRestored => isRestored)
            ? new ToolWriteResult(ToolWriteStatus.Failed, reason, backup)
            : new ToolWriteResult(
                ToolWriteStatus.RestoreFailed,
                Ui.Get("write.restoreFailed"),
                backup);
    }

    /// <param name="menuFile">메뉴 단축키도 고치면 그 파일. 아니면 null.</param>
    private string FindRefusal(CspInstall? install, string toolFile, string? menuFile, string problem)
    {
        if (problem != "")
        {
            return problem;
        }

        if (install is not { IsVerifiedVersion: true })
        {
            return Ui.Get("write.unverifiedVersion");
        }

        if (isCspRunning())
        {
            return CspRunning;
        }

        if (ToolFileInspector.Inspect(toolFile) != ToolFileState.Supported)
        {
            return Ui.Get("write.unsupportedFile");
        }

        // CSP가 저장을 마치지 못하고 꺼지면 남는 파일이다. 그대로 열면 SQLite가 다른 값까지 되돌린다
        return File.Exists(JournalOf(toolFile)) || (menuFile is not null && File.Exists(JournalOf(menuFile)))
            ? Ui.Get("write.pendingSave")
            : "";
    }

    /// <summary>같은 그룹으로 지금 파일의 계획을 다시 계산한다. CSP는 끝날 때 파일을 저장하므로 확인한 때와 다를 수 있다.</summary>
    private static BaseKeyPlan PlanAgain(string settingsFolder, BaseKeyPlan plan) => BaseKeyPlanner.Plan(
        ToolReader.Read(CspSettingsFolder.ToolFilePathIn(settingsFolder)),
        MenuShortcutReader.Read(CspSettingsFolder.MenuShortcutPathIn(settingsFolder)),
        plan.Items.Select(item => item.Group.Uuid).ToList(),
        plan.AppKeys) with
    {
        ColorKey = plan.ColorKey is null ? null : ColorPickKey.Read(CspSettingsFolder.MenuShortcutPathIn(settingsFolder)),
    };

    /// <summary>백업 폴더에서 메뉴 단축키 파일을 두는 곳. 도구 폴더의 파일과 섞이지 않게 CSP와 같은 이름의 폴더에 둔다.</summary>
    private static string MenuBackupIn(string backup, string menuFile) =>
        Path.Combine(backup, Path.GetFileName(Path.GetDirectoryName(menuFile)!), Path.GetFileName(menuFile));

    /// <param name="menuFile">함께 백업할 메뉴 단축키 파일. 고치지 않으면 null.</param>
    private string BackUp(string toolFolder, string? menuFile)
    {
        var name = $"{BackupPrefix}{DateTime.Now.ToString("yyyyMMdd-HHmmss-fff", CultureInfo.InvariantCulture)}";
        var backup = Path.Combine(backupRoot, name);
        Directory.CreateDirectory(backup);
        foreach (var file in Directory.EnumerateFiles(toolFolder, "*", SearchOption.AllDirectories))
        {
            CopyChecked(file, Path.Combine(backup, Path.GetRelativePath(toolFolder, file)));
        }

        if (menuFile is not null)
        {
            CopyChecked(menuFile, MenuBackupIn(backup, menuFile));
        }

        log.Write("setup", new { step = "backup", folder = backup });
        return backup;
    }

    private static void CopyChecked(string file, string copy)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
        File.Copy(file, copy);
        if (!HasSameContent(file, copy))
        {
            throw new IOException("백업한 파일이 원본과 다릅니다");
        }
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
            object value = change.NewKey is { } key ? (long)key : DBNull.Value;
            update.Parameters.AddWithValue("$key", value);
            update.Parameters.AddWithValue("$rowId", rowId);
            update.ExecuteNonQuery();
            expected[new ToolFileCell("Node", rowId, "NodeShortCutKey")] = ToolFileSnapshot.ToText(value);
        }

        return expected;
    }

    /// <summary>메뉴 명령의 행 하나에서 단축키와 수정키 두 칸만 고치고, 바뀌어야 하는 칸과 값을 돌려준다. 행은 새로 넣지 않는다.</summary>
    private static Dictionary<ToolFileCell, string?> Write(SqliteConnection connection, MenuShortcut change)
    {
        using var find = connection.CreateCommand();
        find.CommandText = "SELECT MIN(rowid), shortcut, modifier FROM shortcutmenu WHERE menucommand = $command HAVING COUNT(*) = 1";
        find.Parameters.AddWithValue("$command", change.Command);
        using var reader = find.ExecuteReader();
        if (!reader.Read())
        {
            throw new InvalidDataException("고칠 메뉴 명령을 하나로 정할 수 없습니다");
        }

        var rowId = reader.GetInt64(0);
        var before = (Key: ToolFileSnapshot.ToText(reader.GetValue(1)), Modifier: ToolFileSnapshot.ToText(reader.GetValue(2)));
        var after = (Key: ToolFileSnapshot.ToText(change.KeyName), Modifier: ToolFileSnapshot.ToText((long)change.Modifier));
        reader.Close();

        using var update = connection.CreateCommand();
        update.CommandText = "UPDATE shortcutmenu SET shortcut = $key, modifier = $modifier WHERE rowid = $rowId";
        update.Parameters.AddWithValue("$key", change.KeyName);
        update.Parameters.AddWithValue("$modifier", (long)change.Modifier);
        update.Parameters.AddWithValue("$rowId", rowId);
        update.ExecuteNonQuery();
        var expected = new Dictionary<ToolFileCell, string?>();
        if (after.Key != before.Key)
        {
            expected[new ToolFileCell("shortcutmenu", rowId, "shortcut")] = after.Key;
        }

        if (after.Modifier != before.Modifier)
        {
            expected[new ToolFileCell("shortcutmenu", rowId, "modifier")] = after.Modifier;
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

    internal static string JournalOf(string toolFile) => toolFile + "-journal";

    internal static bool HasSameContent(string first, string second) =>
        ReadAll(first).AsSpan().SequenceEqual(ReadAll(second));

    /// <summary>고치려고 열어 둔 파일도 읽을 수 있게 공유를 허용한다.</summary>
    private static byte[] ReadAll(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        var content = new byte[stream.Length];
        stream.ReadExactly(content);
        return content;
    }

    private sealed record Change(string Uuid, int? NewKey);

    /// <summary>고칠 파일 하나.</summary>
    /// <param name="Write">값을 고치고, 바뀌어야 하는 칸과 값을 돌려준다.</param>
    private sealed record FileEdit(string Path, string BackupPath, Func<SqliteConnection, Dictionary<ToolFileCell, string?>> Write);

    /// <summary>고칠 파일을 모두 열어 다른 프로그램이 쓰지 못하게 잡아 둔다. 적지 않고 닫으면 아무것도 바뀌지 않는다.</summary>
    private sealed class OpenFiles : IDisposable
    {
        private readonly List<(FileEdit Edit, SqliteConnection Connection, SqliteTransaction Transaction)> _files = [];

        public OpenFiles(IEnumerable<FileEdit> edits)
        {
            try
            {
                foreach (var edit in edits)
                {
                    var connection = OpenForWriting(edit.Path);
                    try
                    {
                        _files.Add((edit, connection, connection.BeginTransaction()));
                    }
                    catch
                    {
                        connection.Dispose();
                        throw;
                    }
                }
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        /// <summary>모든 파일에 적은 뒤에 저장한다. 파일마다 바뀌어야 하는 칸과 값을 돌려준다.</summary>
        public List<Dictionary<ToolFileCell, string?>> Write()
        {
            var expected = _files.Select(file => file.Edit.Write(file.Connection)).ToList();
            foreach (var file in _files)
            {
                file.Transaction.Commit();
            }

            return expected;
        }

        public void Dispose()
        {
            foreach (var (_, connection, transaction) in _files)
            {
                transaction.Dispose();
                connection.Dispose();
            }
        }
    }
}

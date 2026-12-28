using System.IO;
using Microsoft.Data.Sqlite;
using PaletteNudge.Csp;
using PaletteNudge.Strings;

namespace PaletteNudge.Tools;

/// <summary>처음 상태로 되돌릴 단축키 하나.</summary>
/// <param name="CurrentKey">지금 CSP의 키 번호. 없으면 0.</param>
/// <param name="OriginalKey">되돌릴 값. 처음 파일에 적힌 그대로라서, 키가 없으면 0이거나 null이다.</param>
internal sealed record KeyRestoreItem(string Uuid, string Name, int CurrentKey, int? OriginalKey);

/// <summary>CSP의 단축키를 처음 상태로 되돌리는 계획(settings-storage FR-015). 파일은 아직 바뀌지 않았다.</summary>
/// <param name="Items">값이 다른 항목만 있다.</param>
/// <param name="Problem">계획을 세울 수 없는 이유. 세웠으면 빈 문자열.</param>
internal sealed record KeyRestorePlan(IReadOnlyList<KeyRestoreItem> Items, string Problem = "")
{
    /// <summary>앱이 지정해서 없앨 화면색 추출 단축키. 없으면 null.</summary>
    public MenuShortcut? ColorKey { get; init; }

    public bool HasChanges => Problem == "" && (Items.Count > 0 || ColorKey is not null);

    public bool IsSameAs(KeyRestorePlan other) =>
        Problem == other.Problem && ColorKey == other.ColorKey && Items.SequenceEqual(other.Items);

    /// <summary>
    /// 보관한 파일과 지금 파일에 모두 있는 도구, 그룹, 서브툴의 단축키를 견준다.
    /// 보관한 뒤에 새로 생겼거나 지운 항목은 넣지 않는다. 메뉴 단축키는 앱이 지정한 화면색 추출 단축키만 넣는다.
    /// </summary>
    /// <param name="settingsFolder">CSP 설정 폴더.</param>
    public static KeyRestorePlan Create(OriginalKeys kept, string settingsFolder)
    {
        try
        {
            if (kept.FindToolFile(settingsFolder) is not { } originalFile)
            {
                return new KeyRestorePlan([], Ui.Get("restore.noOriginal"));
            }

            var currentFile = CspSettingsFolder.ToolFilePathIn(settingsFolder);
            var colorKey = kept.FindMenuFile(settingsFolder) is { } originalMenu
                ? ColorPickKey.FindAssignedByApp(originalMenu, CspSettingsFolder.MenuShortcutPathIn(settingsFolder))
                : null;
            var original = ToolDatabase.Read(originalFile, ReadKeys);
            return new KeyRestorePlan(
            [
                .. ToolDatabase.Read(currentFile, ReadKeys)
                    .Where(node => original.TryGetValue(node.Key, out var before) && (before.Key ?? 0) != (node.Value.Key ?? 0))
                    .Select(node => new KeyRestoreItem(node.Key, node.Value.Name, node.Value.Key ?? 0, original[node.Key].Key)),
            ])
            {
                ColorKey = colorKey,
            };
        }
        catch (Exception e) when (ToolDatabase.IsFailure(e) || e is InvalidDataException)
        {
            return new KeyRestorePlan([], Ui.Get("restore.readFailed"));
        }
    }

    private static Dictionary<string, (string Name, int? Key)> ReadKeys(SqliteConnection connection)
    {
        using var command = connection.CreateCommand();
        // 고유 ID가 겹치면 어느 항목인지 정할 수 없어 뺀다
        command.CommandText =
            """
            SELECT NodeUuid, IFNULL(NodeName, ''), NodeShortCutKey FROM Node
            WHERE LENGTH(NodeUuid) = 16 GROUP BY NodeUuid HAVING COUNT(*) = 1 ORDER BY MIN(rowid)
            """;
        using var reader = command.ExecuteReader();
        var keys = new Dictionary<string, (string, int?)>();
        while (reader.Read())
        {
            keys[Convert.ToHexString((byte[])reader.GetValue(0))] = (reader.GetString(1), reader.IsDBNull(2) ? null : reader.GetInt32(2));
        }

        return keys;
    }
}

using System.IO;
using Microsoft.Data.Sqlite;
using PaletteNudge.Csp;

namespace PaletteNudge.Tools;

/// <param name="HasBrokenLinks">항목의 연결이 끊기거나 순환해서 읽은 데까지만 들어 있는지.</param>
/// <param name="UsedKeys">숨긴 서브툴까지 파일의 모든 항목이 쓰는 단축키 값. 여러 항목이 같은 키를 쓰면 그만큼 들어 있다.</param>
internal sealed record ToolReadResult(IReadOnlyList<Tool> Tools, bool HasBrokenLinks, IReadOnlyList<int> UsedKeys)
{
    public static ToolReadResult Empty { get; } = new([], HasBrokenLinks: false, []);

    /// <summary>단축키 값마다 그 키를 쓰는 도구나 서브툴의 이름. 여럿이면 보이는 항목을 먼저 고른다.</summary>
    public IReadOnlyDictionary<int, string> KeyOwners { get; init; } = new Dictionary<int, string>();

    /// <summary>숨긴 서브툴까지 단축키가 있는 모든 도구, 그룹, 서브툴. 보이는 항목이 먼저다.</summary>
    public IReadOnlyList<KeyUser> KeyUsers { get; init; } = [];
}

/// <summary>단축키를 가진 도구, 그룹, 서브툴 하나.</summary>
/// <param name="Key">CSP에 저장된 단축키 값.</param>
internal sealed record KeyUser(string Uuid, string Name, int Key);

/// <summary>도구 파일에서 도구, 보조 도구 그룹, 서브툴을 CSP에 보이는 순서로 읽는다(FR-026).</summary>
internal static class ToolReader
{
    private const int UuidLength = 16;

    public static ToolReadResult Read(string path) => ToolDatabase.Read(path, Read);

    private static ToolReadResult Read(SqliteConnection connection)
    {
        // 두 표를 읽는 사이에 CSP가 저장해도 같은 시점의 내용을 읽는다
        using var transaction = connection.BeginTransaction(deferred: true);
        var root = ReadRoot(connection);
        var nodes = ReadNodes(connection);
        if (root is null || !nodes.TryGetValue(root, out var rootNode))
        {
            throw new InvalidDataException("도구 목록의 시작 항목이 없습니다");
        }

        var links = new Links(nodes);
        var tools = links.ChildrenOf(rootNode)
            .Select(tool => new Tool(tool.Uuid, tool.Name, links.ChildrenOf(tool)
                .Select(group => new SubToolGroup(group.Uuid, group.Name, links.ChildrenOf(group)
                    .Where(subTool => !subTool.IsHidden)
                    .Select(subTool => new SubTool(subTool.Uuid, subTool.Name, subTool.ShortcutKey))
                    .ToList(), group.ShortcutKey))
                .ToList(), tool.ShortcutKey))
            .ToList();
        var usedKeys = nodes.Values.Select(node => node.ShortcutKey).Where(key => key != 0).ToList();
        var keyUsers = nodes.Values
            .Where(node => node.ShortcutKey != 0)
            .OrderBy(node => node.IsHidden)
            .Select(node => new KeyUser(node.Uuid, node.Name, node.ShortcutKey))
            .ToList();
        var keyOwners = keyUsers
            .GroupBy(user => user.Key)
            .ToDictionary(group => group.Key, group => group.First().Name);
        return new ToolReadResult(tools, links.AreBroken, usedKeys) { KeyOwners = keyOwners, KeyUsers = keyUsers };
    }

    private static string? ReadRoot(SqliteConnection connection)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT RootUuid FROM Manager LIMIT 1";
        return ToUuid(command.ExecuteScalar());
    }

    private static Dictionary<string, Node> ReadNodes(SqliteConnection connection)
    {
        using var command = connection.CreateCommand();
        command.CommandText =
            """
            SELECT NodeUuid, NodeNextUuid, NodeFirstChildUuid, IFNULL(NodeName, ''), IFNULL(NodeShortCutKey, 0), IFNULL(NodeHidden, 0)
            FROM Node
            """;
        using var reader = command.ExecuteReader();
        var nodes = new Dictionary<string, Node>();
        while (reader.Read())
        {
            if (ToUuid(reader.GetValue(0)) is { } uuid)
            {
                nodes[uuid] = new Node(
                    uuid,
                    ToUuid(reader.GetValue(1)),
                    ToUuid(reader.GetValue(2)),
                    reader.GetString(3),
                    reader.GetInt32(4),
                    reader.GetInt32(5) != 0);
            }
        }

        return nodes;
    }

    // CSP는 이어지는 항목이 없으면 NULL이 아니라 1바이트 값을 적는다
    private static string? ToUuid(object? value) =>
        value is byte[] { Length: UuidLength } bytes ? Convert.ToHexString(bytes) : null;

    private sealed record Node(string Uuid, string? Next, string? FirstChild, string Name, int ShortcutKey, bool IsHidden);

    private sealed class Links(Dictionary<string, Node> nodes)
    {
        private readonly HashSet<string> _visited = [];

        public bool AreBroken { get; private set; }

        /// <summary>첫 자식부터 다음 항목 연결을 따라간다. 없는 항목이나 이미 지난 항목을 만나면 멈춘다.</summary>
        public List<Node> ChildrenOf(Node parent)
        {
            var children = new List<Node>();
            for (var uuid = parent.FirstChild; uuid is not null;)
            {
                if (!nodes.TryGetValue(uuid, out var node) || !_visited.Add(uuid))
                {
                    AreBroken = true;
                    break;
                }

                children.Add(node);
                uuid = node.Next;
            }

            return children;
        }
    }
}

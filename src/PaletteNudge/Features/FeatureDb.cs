using System.IO;
using System.Text;
using PaletteNudge.Strings;

namespace PaletteNudge.Features;

/// <summary>
/// 앱에 내장한 기능 DB(CSV)를 읽는다(D14). 실행 파일 옆의 <c>features.csv</c>가 있으면 그것을 먼저 쓰고,
/// 없거나 깨졌으면 내장 목록을 쓴다. 같은 ID가 두 번 있으면 앞의 것만 쓴다.
/// </summary>
internal sealed class FeatureDb
{
    public const string FileName = "features.csv";

    private static readonly Encoding StrictUtf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: true, throwOnInvalidBytes: true);
    private static readonly string[] Columns = ["id", "kind", "stage", "name", "description", "command", "defaultKeys", "steps"];

    /// <summary>없어도 되는 열. 1이면 먼저 볼 기능이다(D13).</summary>
    private const string FirstColumn = "first";

    private readonly Dictionary<string, FeatureItem> _byId;

    private FeatureDb(IReadOnlyList<FeatureItem> items, string problem)
    {
        Items = items;
        Problem = problem;
        _byId = items.ToDictionary(item => item.Id);
    }

    /// <summary>파일 순서대로의 모든 항목.</summary>
    public IReadOnlyList<FeatureItem> Items { get; }

    /// <summary>실행 파일 옆의 파일을 읽지 못한 이유. 읽었거나 파일이 없으면 빈 문자열.</summary>
    public string Problem { get; }

    /// <summary>앱에 내장한 기능 DB.</summary>
    public static FeatureDb BuiltIn { get; } = ReadBuiltIn();

    /// <summary>실행 파일 옆의 기능 DB를 읽는다. 없거나 읽을 수 없으면 내장 목록을 쓴다.</summary>
    public static FeatureDb Load(string path)
    {
        try
        {
            using var reader = new StreamReader(path, StrictUtf8);
            return new FeatureDb(Parse(reader), "");
        }
        catch (FileNotFoundException)
        {
            return BuiltIn;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or FormatException or DecoderFallbackException)
        {
            return new FeatureDb(BuiltIn.Items, e.GetType().Name);
        }
    }

    /// <summary>시험용. 주어진 CSV 내용으로 만든다.</summary>
    public static FeatureDb FromText(string csv)
    {
        using var reader = new StringReader(csv);
        return new FeatureDb(Parse(reader), "");
    }

    /// <summary>ID로 항목을 찾는다. 없으면 null.</summary>
    public FeatureItem? Find(string id) => _byId.GetValueOrDefault(id);

    /// <summary>이름, 설명, 작업 단계에 글자가 들어 있는 항목. 비우면 모두 돌려준다.</summary>
    public IReadOnlyList<FeatureItem> Search(string text) =>
        text.Trim() is not { Length: > 0 } trimmed ? Items
        : [.. Items.Where(item => Contains(item.Name, trimmed) || Contains(item.Description, trimmed) || Contains(item.Stage, trimmed))];

    private static bool Contains(string value, string text) => value.Contains(text, StringComparison.CurrentCultureIgnoreCase);

    private static FeatureDb ReadBuiltIn()
    {
        using var stream = typeof(FeatureDb).Assembly.GetManifestResourceStream(FileName)
            ?? throw new InvalidOperationException($"내장 기능 DB {FileName}이 없습니다");
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return new FeatureDb(Parse(reader), "");
    }

    /// <summary>첫 행의 열 이름으로 칸을 찾는다. ID나 이름이 비었거나 종류를 모르는 행은 건너뛴다.</summary>
    private static List<FeatureItem> Parse(TextReader reader)
    {
        var rows = CsvRows.Read(reader).ToList();
        if (rows.Count == 0)
        {
            throw new FormatException("열 이름 행이 없습니다");
        }

        var header = rows[0].Select(name => name.Trim()).ToList();
        var index = Columns.ToDictionary(column => column, header.IndexOf);
        if (index.Values.Any(position => position < 0))
        {
            throw new FormatException("기능 DB의 열이 모자랍니다");
        }

        index[FirstColumn] = header.IndexOf(FirstColumn);

        var items = new List<FeatureItem>();
        var ids = new HashSet<string>();
        foreach (var row in rows.Skip(1))
        {
            string Cell(string column) => index[column] is var position && position >= 0 && position < row.Count ? row[position].Trim() : "";
            FeatureKind? kind = Cell("kind") switch
            {
                "shortcut" => FeatureKind.Shortcut,
                "macro" => FeatureKind.Macro,
                _ => null,
            };
            if (kind is { } value && Cell("id") is { Length: > 0 } id && Cell("name") != "" && ids.Add(id))
            {
                items.Add(new FeatureItem(
                    id, value, Cell("stage"), Cell("name"), Cell("description"), Cell("command"), Split(Cell("defaultKeys")), Split(Cell("steps")))
                {
                    IsFirst = Cell(FirstColumn) == "1",
                });
            }
        }

        return items;
    }

    private static List<string> Split(string cell) => [.. cell.Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)];
}

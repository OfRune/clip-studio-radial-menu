using System.Globalization;
using System.IO;
using System.Text;

namespace PaletteNudge.Strings;

/// <summary>
/// 화면 문구를 문구 파일(CSV)에서 찾는다(FR-024). 첫 열은 항목 키, 나머지 열은 언어별 문구이고 지금은 한국어(ko) 열만 쓴다.
/// 파일은 엑셀에서 바로 열리도록 BOM이 있는 UTF-8로 둔다. BOM이 없어도 UTF-8이면 읽는다.
/// 파일에 없거나 비어 있는 항목은 앱에 내장한 한국어 문구로 보인다. 항목 키는 화면에 보이지 않는다.
/// </summary>
internal sealed class StringTable
{
    public const string FileName = "strings.csv";

    private const string KeyColumn = "key";

    /// <summary>UTF-8이 아닌 파일(엑셀에서 "CSV"로 저장한 CP949 등)은 글자가 깨져 보이지 않도록 깨진 파일로 본다.</summary>
    private static readonly Encoding StrictUtf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: true, throwOnInvalidBytes: true);
    private const string LanguageColumn = "ko";

    private readonly IReadOnlyDictionary<string, string> _builtIn;
    private readonly IReadOnlyDictionary<string, string> _file;

    private StringTable(IReadOnlyDictionary<string, string> builtIn, IReadOnlyDictionary<string, string> file, string problem)
    {
        _builtIn = builtIn;
        _file = file;
        Problem = problem;
    }

    /// <summary>문구 파일을 읽지 못한 이유. 읽었거나 파일이 없으면 빈 문자열.</summary>
    public string Problem { get; }

    /// <summary>앱에 내장한 문구.</summary>
    public static StringTable BuiltIn { get; } = new(ReadBuiltIn(), new Dictionary<string, string>(), "");

    /// <summary>문구 파일을 읽는다. 없거나 읽을 수 없으면 내장 문구만 쓴다.</summary>
    public static StringTable Load(string path)
    {
        try
        {
            using var reader = new StreamReader(path, StrictUtf8);
            return new StringTable(BuiltIn._builtIn, Parse(reader), "");
        }
        catch (FileNotFoundException)
        {
            return BuiltIn;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or FormatException or DecoderFallbackException)
        {
            return new StringTable(BuiltIn._builtIn, new Dictionary<string, string>(), e.GetType().Name);
        }
    }

    /// <summary>시험용. 내장 문구 위에 주어진 문구 파일 내용을 얹는다.</summary>
    public static StringTable FromText(string csv)
    {
        using var reader = new StringReader(csv);
        return new StringTable(BuiltIn._builtIn, Parse(reader), "");
    }

    /// <summary>내장 문구에 있는 항목 키.</summary>
    public IEnumerable<string> Keys => _builtIn.Keys;

    public string Get(string key) =>
        _file.TryGetValue(key, out var text) && text != "" ? text : _builtIn.GetValueOrDefault(key, "");

    /// <summary><c>{0}</c>처럼 자리를 적은 문구를 채운다. 문구 파일에서 자리를 잘못 적었으면 내장 문구로 채운다.</summary>
    public string Format(string key, params object?[] args)
    {
        try
        {
            return string.Format(CultureInfo.CurrentCulture, Get(key), args);
        }
        catch (FormatException)
        {
            return string.Format(CultureInfo.CurrentCulture, _builtIn.GetValueOrDefault(key, ""), args);
        }
    }

    private static Dictionary<string, string> ReadBuiltIn()
    {
        using var stream = typeof(StringTable).Assembly.GetManifestResourceStream(FileName)
            ?? throw new InvalidOperationException($"내장 문구 {FileName}이 없습니다");
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return Parse(reader);
    }

    /// <summary>
    /// 첫 행의 열 이름에서 항목 키와 한국어 열을 찾는다. 따옴표 안의 쉼표, 줄바꿈, 두 번 쓴 따옴표를 읽는다.
    /// 따옴표는 칸의 처음에만 열 수 있고, 닫은 뒤에는 칸이나 행이 끝나야 한다. 어기면 깨진 파일로 본다.
    /// </summary>
    private static Dictionary<string, string> Parse(TextReader reader)
    {
        var rows = ReadRows(reader).ToList();
        if (rows.Count == 0)
        {
            throw new FormatException("열 이름 행이 없습니다");
        }

        var header = rows[0].Select(name => name.Trim()).ToList();
        var keyIndex = header.IndexOf(KeyColumn);
        var textIndex = header.IndexOf(LanguageColumn);
        if (keyIndex < 0 || textIndex < 0)
        {
            throw new FormatException("key 또는 ko 열이 없습니다");
        }

        var table = new Dictionary<string, string>();
        foreach (var row in rows.Skip(1))
        {
            var key = keyIndex < row.Count ? row[keyIndex].Trim() : "";
            if (key != "" && !table.ContainsKey(key))
            {
                table[key] = textIndex < row.Count ? row[textIndex] : "";
            }
        }

        return table;
    }

    private static IEnumerable<List<string>> ReadRows(TextReader reader)
    {
        var row = new List<string>();
        var field = new StringBuilder();
        var quoted = false;
        var closed = false;
        int c;
        while ((c = reader.Read()) >= 0)
        {
            var ch = (char)c;
            if (closed && ch is not (',' or '\r' or '\n'))
            {
                throw new FormatException("닫은 따옴표 뒤에 글자가 있습니다");
            }

            if (quoted)
            {
                if (ch != '"')
                {
                    field.Append(ch);
                }
                else if (reader.Peek() == '"')
                {
                    field.Append('"');
                    reader.Read();
                }
                else
                {
                    quoted = false;
                    closed = true;
                }
            }
            else if (ch == '"')
            {
                if (field.Length > 0)
                {
                    throw new FormatException("따옴표는 칸의 처음에만 쓸 수 있습니다");
                }

                quoted = true;
            }
            else if (ch == ',')
            {
                row.Add(field.ToString());
                field.Clear();
                closed = false;
            }
            else if (ch == '\n')
            {
                row.Add(field.ToString());
                field.Clear();
                closed = false;
                yield return row;
                row = [];
            }
            else if (ch != '\r' || reader.Peek() != '\n')
            {
                field.Append(ch);
            }
        }

        if (quoted)
        {
            throw new FormatException("따옴표가 닫히지 않았습니다");
        }

        if (field.Length > 0 || row.Count > 0)
        {
            row.Add(field.ToString());
            yield return row;
        }
    }
}

using System.IO;
using System.Text;

namespace PaletteNudge.Strings;

/// <summary>문구 파일과 기능 DB가 함께 쓰는 CSV 읽기.</summary>
internal static class CsvRows
{
    /// <summary>
    /// CSV의 행을 칸 목록으로 읽는다. 따옴표 안의 쉼표, 줄바꿈, 두 번 쓴 따옴표를 읽는다.
    /// 따옴표는 칸의 처음에만 열 수 있고, 닫은 뒤에는 칸이나 행이 끝나야 한다. 어기면 <see cref="FormatException"/>을 던진다.
    /// </summary>
    public static IEnumerable<List<string>> Read(TextReader reader)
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

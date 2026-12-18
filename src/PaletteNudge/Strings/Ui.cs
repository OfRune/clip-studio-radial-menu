namespace PaletteNudge.Strings;

/// <summary>화면 문구를 가져오는 곳(FR-024). 앱이 시작할 때 문구 파일을 읽은 표로 한 번 바꾸고, 그 전과 시험에서는 내장 문구를 쓴다.</summary>
internal static class Ui
{
    public static StringTable Table { get; set; } = StringTable.BuiltIn;

    public static string Get(string key) => Table.Get(key);

    public static string Format(string key, params object?[] args) => Table.Format(key, args);
}

using Microsoft.Data.Sqlite;

namespace PaletteNudge.Tests.Tools;

/// <summary>시험용 도구 파일. 항목은 1바이트 번호로 가리키고, 0은 이어지는 항목이 없다는 뜻이다.</summary>
internal static class FakeToolFile
{
    public const byte Root = 1;

    /// <summary>도구 "펜" 안에 그룹 "펜"(G펜, 숨김, 둥근 펜)과 "마커"(사인펜)가 있는 파일을 만든다.</summary>
    public static void CreatePens(string path)
    {
        Create(path);
        AddNode(path, Root, "", firstChild: 2);
        AddNode(path, 2, "펜", firstChild: 3);
        AddNode(path, 3, "펜", next: 4, firstChild: 7);
        AddNode(path, 4, "마커", firstChild: 8);
        AddNode(path, 5, "둥근 펜", shortcutKey: 49);
        AddNode(path, 6, "숨김", next: 5, isHidden: true);
        AddNode(path, 7, "G펜", next: 6);
        AddNode(path, 8, "사인펜");
    }

    /// <summary>메뉴 단축키 파일을 만든다. 수정키는 CSP의 비트 값(Ctrl이 4)이고 없으면 0이다.</summary>
    public static void CreateMenu(string path, params (string Key, int Modifier)[] shortcuts)
    {
        Execute(path, "CREATE TABLE shortcutmenu(menucommandtype TEXT, menucommand TEXT, shortcut TEXT, modifier INTEGER)");
        foreach (var (key, modifier) in shortcuts)
        {
            Execute(path, $"INSERT INTO shortcutmenu VALUES ('advancedcommand', 'command', '{key}', {modifier})");
        }
    }

    /// <summary>앞뒤 서브툴로 가는 명령을 더한다. 실제 CSP의 단축키 표에는 늘 있고 기본 단축키는 쉼표와 마침표다.</summary>
    public static void AddStepCommands(string path, string previous = ",", string next = ".")
    {
        AddMenuCommand(path, "subtoolprevioussubtool", previous);
        AddMenuCommand(path, "subtoolnextsubtool", next);
    }

    /// <summary>메뉴 명령 하나를 더한다. CSP는 단축키가 없는 명령의 키 자리에 글자 NULL을 적는다.</summary>
    public static void AddMenuCommand(string path, string command, string key = "NULL", int modifier = 0) =>
        Execute(path, $"INSERT INTO shortcutmenu VALUES ('advancedcommand', '{command}', '{key}', {modifier})");

    /// <summary>새로 설치한 CSP의 단축키 파일. 단축키 설정 창을 확인하기 전이라 단축키 표가 없다.</summary>
    public static void CreateCleanMenu(string path) => Execute(
        path, "CREATE TABLE shortcutinfo(UseMultilingualSupportingCommandShortcut INTEGER); INSERT INTO shortcutinfo VALUES (0)");

    public static void Create(string path) => Execute(
        path,
        $"""
        CREATE TABLE Manager(RootUuid BLOB);
        INSERT INTO Manager VALUES ({Uuid(Root)});
        CREATE TABLE Node(NodeUuid BLOB, NodeNextUuid BLOB, NodeFirstChildUuid BLOB, NodeShortCutKey INTEGER, NodeName TEXT, NodeHidden INTEGER);
        """);

    /// <summary>도구 파일을 저장한 CSP를 나타내는 번호를 적는다. 1.13.2는 138, 5.2.2는 146이다.</summary>
    public static void AddVersion(string path, int version) =>
        Execute(path, $"ALTER TABLE Manager ADD COLUMN Version INTEGER; UPDATE Manager SET Version = {version}");

    public static void AddNode(
        string path, byte id, string name, byte next = 0, byte firstChild = 0, int shortcutKey = 0, bool isHidden = false) =>
        Execute(
            path,
            $"INSERT INTO Node VALUES ({Uuid(id)}, {Uuid(next)}, {Uuid(firstChild)}, {shortcutKey}, '{name}', {(isHidden ? 1 : 0)})");

    public static void Execute(string path, string sql)
    {
        using var connection = new SqliteConnection($"Data Source={path};Pooling=False");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    /// <summary>번호를 16바이트 ID의 SQL 값으로 바꾼다. 이어지는 항목이 없으면 CSP처럼 1바이트 값이다.</summary>
    public static string Uuid(byte id) => id == 0 ? "x'00'" : $"x'{id:X32}'";
}

using System.Windows.Media;

namespace PaletteNudge.Theming;

/// <summary>앱 화면의 색 한 벌(app-ui FR-056). 값은 main-app design 6.6절의 표를 따른다.</summary>
/// <param name="Id">설정 파일에 저장하는 이름.</param>
/// <param name="Window">창 바탕.</param>
/// <param name="Card">창 위에 올린 카드와 목록, 펼친 메뉴.</param>
/// <param name="Control">버튼과 입력칸.</param>
/// <param name="ControlHover">마우스를 올린 버튼과 입력칸.</param>
/// <param name="Accent">고른 것과 켜진 것. 위에 흰 글자를 올린다.</param>
/// <param name="AccentLight">얇은 선처럼 <paramref name="Accent"/>로는 잘 보이지 않는 곳의 강조.</param>
/// <param name="EmptyPiece">연결이 없는 조각과 아이콘.</param>
/// <param name="CirclePanel">설정 창에서 원과 미리 보기 뒤에 까는 판.</param>
internal sealed record Theme(
    string Id, Color Window, Color Card, Color Control, Color ControlHover, Color Accent, Color AccentLight, Color EmptyPiece, Color CirclePanel)
{
    /// <summary>처음 테마. 창 바탕과 카드의 회색은 CSP 1.13.2의 어두운 화면 색에 맞춘 것이다.</summary>
    public static Theme Gray { get; } = new(
        "gray", Rgb(0x3F4042), Rgb(0x4B4C4F), Rgb(0x5C5D5F), Rgb(0x6A6B6E), Rgb(0x4A76BC), Rgb(0xA9C8FA), Rgb(0x47484A), Rgb(0x37383A));

    public static Theme DarkGray { get; } = new(
        "darkGray", Rgb(0x313131), Rgb(0x3F4042), Rgb(0x4F4F52), Rgb(0x5C5D5F), Rgb(0x4C658D), Rgb(0xA6B8D3), Rgb(0x38393B), Rgb(0x29292A));

    /// <summary>이름으로 찾는다. 모르는 이름이면 처음 테마.</summary>
    public static Theme Find(string id) => id == DarkGray.Id ? DarkGray : Gray;

    private static Color Rgb(int value) => Color.FromRgb((byte)(value >> 16), (byte)(value >> 8), (byte)value);
}

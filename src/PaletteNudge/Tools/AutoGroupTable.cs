namespace PaletteNudge.Tools;

/// <summary>
/// 첫 설정 도움이 기준 키를 자동으로 지정하는 그룹 10개(tool-group FR-031). 목록 순서가 우선순위다.
/// 이름은 언어마다 달라서 그룹의 고유 ID(NodeUuid)로 찾는다.
/// </summary>
internal static class AutoGroupTable
{
    public static IReadOnlyList<string> GroupUuids { get; } =
    [
        "9B3378C0A0314A1E86A0AF11303FC6CB", // 펜 > 펜
        "D30466C5CEA94D11A00BD73D84CF1A29", // 연필 > 연필
        "F14961A9DBDB4EF6870C7D9087E3CA4A", // 지우개 > 지우개
        "55084CBD9A82433C856E142816586D32", // 붓 > 수채
        "CEC0EF04EEB647FCA0C56419F46A501D", // 붓 > 두껍게 칠하기
        "0B2A1A7BF7444EAFBDFB9E6CDB4935DA", // 에어브러시 > 에어브러시
        "E77095D942D94D6A81E92102DD0EB9B7", // 색 혼합 > 색 혼합
        "A3B031B0E3C846D282045AECA1325581", // 채우기 > 채우기
        "545849AA82EB461BB4CD27DDC9345ED9", // 선택 범위 > 선택 범위
        "43A20A6BE0374D1B81AE970F0D11FF10", // 펜 > 마커
    ];

    public static bool Contains(string groupUuid) => GroupUuids.Contains(groupUuid);
}

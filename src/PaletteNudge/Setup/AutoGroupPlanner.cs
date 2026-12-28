using PaletteNudge.Tools;

namespace PaletteNudge.Setup;

/// <summary>
/// 자동 등록 그룹(<see cref="AutoGroupTable"/>) 중 사용자의 CSP에 있는 그룹의 기준 키를 우선순위대로 계획한다(FR-031).
/// 쓸 수 있는 키가 모자라면 앞선 그룹부터 받고, 못 받은 그룹은 계획에 이유가 적힌다.
/// </summary>
internal static class AutoGroupPlanner
{
    /// <param name="appKeys">앱이 바로 실행 키와 세트 키로 받는 가상 키 코드. 없으면 null.</param>
    public static BaseKeyPlan Plan(ToolReadResult read, IReadOnlySet<string>? menuKeys, IReadOnlySet<int>? appKeys = null) =>
        BaseKeyPlanner.Plan(read, menuKeys, AutoGroupTable.GroupUuids, appKeys);
}

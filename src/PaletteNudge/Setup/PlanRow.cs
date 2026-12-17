using PaletteNudge.Tools;

namespace PaletteNudge.Setup;

/// <summary>확인 화면의 그룹 하나.</summary>
/// <param name="Title">도구와 그룹 이름.</param>
/// <param name="Summary">기준 서브툴과 키. 정할 수 없으면 그 이유.</param>
/// <param name="Warning">없어지는 기존 키. 없으면 빈 문자열.</param>
/// <param name="Sequences">서브툴마다 고르는 데 보낼 키 순서.</param>
internal sealed record PlanRow(
    string GroupUuid, string Title, string Summary, string Warning, IReadOnlyList<string> Sequences)
{
    /// <summary>기존 키가 없어지는 그룹은 여기서 뺄 수 있다.</summary>
    public bool CanExclude => Warning != "";

    public bool HasSequences => Sequences.Count > 0;

    public string ExcludeName => $"{Title} 제외";

    public string SequencesName => $"{Title} 키 순서";

    public static PlanRow Create(BaseKeyPlanItem item)
    {
        var title = $"{item.ToolName} › {item.Group.Name}";
        if (item.Base is not { } start)
        {
            return new PlanRow(item.Group.Uuid, title, $"지정하지 않음: {item.Problem}", "", []);
        }

        var place = $"{start.Index + 1}번째 {start.SubTool.Name}";
        return new PlanRow(
            item.Group.Uuid,
            title,
            item.IsChange ? $"{place}에 {start.Key.Name} 지정" : $"{place}에 이미 {start.Key.Name}이 있어 그대로 씀",
            item.ReplacedKey == "" ? "" : $"기존 단축키 {item.ReplacedKey}이(가) 없어집니다",
            item.Group.SubTools
                .Select((subTool, index) =>
                    $"{subTool.Name}: {KeySequenceBuilder.Build(item.Group.SubTools, start, index).KeysText}")
                .ToList());
    }
}

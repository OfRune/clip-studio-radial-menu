using PaletteNudge.Tools;

namespace PaletteNudge.Slots;

/// <summary>
/// 슬롯에 연결한 서브툴, 도구·그룹, 기능, 키 조합(FR-003, FR-052). 서브툴과 도구·그룹은 고유 ID로, 기능은 기능 DB의 ID로 찾고
/// 이름은 화면에만 쓴다(FR-027, D17). 키 조합은 앞서 저장한 연결만 남아 있다.
/// </summary>
/// <param name="SubToolUuid">서브툴의 고유 ID. 서브툴이 아니면 null.</param>
/// <param name="Combination">보낼 키 조합. 키 조합이 아니면 null.</param>
/// <param name="Name">CSP의 서브툴, 도구, 그룹 이름이나 키 조합을 적은 글자.</param>
/// <param name="Label">사용자가 정하는 표시 이름. 1~20자.</param>
/// <param name="Description">연결에 대한 설명. 입력하는 화면은 없고 저장된 값을 지킨다.</param>
internal sealed record SlotLink(string? SubToolUuid, KeyCombination? Combination, string Name, string Label, string Description)
{
    public const int MaxLabelLength = 20;

    /// <summary>도구·그룹으로 바꾸기 연결의 대상. 아니면 null.</summary>
    public SwitchTarget? Switch { get; init; }

    /// <summary>기능 DB 항목의 ID. 기능 연결이 아니면 null.</summary>
    public string? FeatureId { get; init; }

    /// <summary>로그에 남길 연결 종류.</summary>
    public string TypeName => Switch?.TypeName ?? (FeatureId is not null ? "feature" : Combination is null ? "subTool" : "keys");

    /// <summary>로그에 남길 서브툴, 도구, 그룹의 고유 ID. 키 조합이면 null.</summary>
    public string? TargetUuid => Switch?.Uuid ?? SubToolUuid;

    /// <summary>표시 이름을 서브툴 이름으로 정한 새 연결.</summary>
    public static SlotLink Create(string subToolUuid, string name) => new(subToolUuid, null, name, LabelFrom(name), "");

    public static SlotLink Create(SwitchTarget target, string name) =>
        new(null, null, name, LabelFrom(name), "") { Switch = target };

    /// <summary>표시 이름을 기능 이름으로 정한 새 연결.</summary>
    public static SlotLink CreateFeature(string featureId, string name) =>
        new(null, null, name, LabelFrom(name), "") { FeatureId = featureId };

    public static SlotLink Create(KeyCombination combination) =>
        new(null, combination, combination.Text, LabelFrom(combination.Text), "");

    /// <summary>표시 이름을 바꾼다. 비우면 서브툴이나 기능의 이름, 키 조합으로 되돌린다.</summary>
    public SlotLink WithLabel(string label) => this with { Label = LabelFrom(string.IsNullOrWhiteSpace(label) ? Name : label) };

    /// <summary>CSP에서 바뀐 이름을 따라간다. 사용자가 따로 정한 표시 이름은 그대로 둔다.</summary>
    public SlotLink WithName(string name) =>
        this with { Name = name, Label = Label == LabelFrom(Name) ? LabelFrom(name) : Label };

    private static string LabelFrom(string text)
    {
        var label = text.Trim();
        if (label.Length <= MaxLabelLength)
        {
            return label;
        }

        // 이모지처럼 두 칸을 쓰는 글자의 가운데를 자르지 않는다
        var length = char.IsHighSurrogate(label[MaxLabelLength - 1]) ? MaxLabelLength - 1 : MaxLabelLength;
        return label[..length].TrimEnd();
    }
}

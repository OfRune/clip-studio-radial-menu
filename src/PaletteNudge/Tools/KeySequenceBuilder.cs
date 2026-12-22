using PaletteNudge.Relay;
using PaletteNudge.Strings;

namespace PaletteNudge.Tools;

/// <summary>그룹에서 이동을 시작하는 서브툴.</summary>
/// <param name="Index">그룹 안의 순서. 0부터 센다.</param>
internal sealed record BaseSubTool(SubTool SubTool, int Index, BaseKey Key);

/// <param name="Base">쓸 수 있는 기준 서브툴. 없으면 null.</param>
/// <param name="Problem">기준 서브툴을 쓸 수 없는 이유. 쓸 수 있으면 빈 문자열.</param>
internal sealed record BaseResult(BaseSubTool? Base, string Problem);

/// <param name="Keys">보낼 키 순서. 만들 수 없으면 null.</param>
/// <param name="Base">이동을 시작하는 기준 서브툴.</param>
/// <param name="Problem">키 순서를 만들 수 없는 이유. 만들었으면 빈 문자열.</param>
internal sealed record SequenceResult(KeySequence? Keys, BaseSubTool? Base, string Problem);

/// <summary>읽은 도구 목록에서 기준 서브툴과, 목표 서브툴까지 보낼 키 순서를 계산한다(FR-028, FR-029).</summary>
internal sealed class KeySequenceBuilder
{
    private readonly ToolReadResult _read;
    private readonly List<SubToolGroup> _groups;
    private readonly HashSet<int> _sharedKeys;
    private readonly IReadOnlySet<string>? _menuKeys;

    /// <param name="menuKeys">메뉴 명령과 자동 동작이 수정키 없이 쓰는 키의 이름. 모르면 null이고 겹침을 확인하지 않는다.</param>
    public KeySequenceBuilder(ToolReadResult read, IReadOnlySet<string>? menuKeys)
    {
        (_read, _menuKeys) = (read, menuKeys);
        _groups = read.Tools.SelectMany(tool => tool.Groups).ToList();
        // 숨긴 서브툴과 겹쳐도 안 되므로 목록이 아니라 파일의 모든 키를 본다
        _sharedKeys = read.UsedKeys
            .GroupBy(key => key)
            .Where(sameKey => sameKey.Count() > 1)
            .Select(sameKey => sameKey.Key)
            .ToHashSet();
    }

    /// <summary>목록에 보이는 서브툴을 고유 ID로 찾는다. 지웠거나 숨긴 서브툴이면 null.</summary>
    public SubTool? Find(string uuid) => _groups.SelectMany(group => group.SubTools).FirstOrDefault(subTool => subTool.Uuid == uuid);

    /// <summary>단축키가 기준 키(F13~F24, F9~F12)인 서브툴 중 그룹에서 가장 앞의 것을 찾는다.</summary>
    public BaseResult FindBase(SubToolGroup group)
    {
        var found = group.SubTools
            .Select((subTool, index) => (subTool, index, key: KeyValueTable.FindBaseKey(subTool.ShortcutKey)))
            .FirstOrDefault(item => item.key is not null);
        if (found.key is not { } key)
        {
            return new BaseResult(null, Ui.Get("sequence.noBaseKey"));
        }

        // 같은 키를 여러 서브툴이 가지면 누를 때마다 번갈아 선택되어 시작 위치를 알 수 없다
        if (_sharedKeys.Contains(key.CspValue))
        {
            return new BaseResult(null, Ui.Format("sequence.toolOverlap", key.Name));
        }

        return _menuKeys?.Contains(key.Name) == true
            ? new BaseResult(null, Ui.Format("sequence.menuOverlap", key.Name))
            : new BaseResult(new BaseSubTool(found.subTool, found.index, key), "");
    }

    /// <summary>
    /// 서브툴이 든 그룹에 기준 키가 하나도 없으면, 그 그룹에 남은 기준 키를 지정하는 계획(FR-031 남은 기준 키).
    /// 그룹에 이미 기준 키가 있으면(겹쳐 쓸 수 없어도) 새로 지정하지 않으므로 null이다. 서브툴이 목록에 없어도 null이다.
    /// </summary>
    /// <returns>지정할 수 있으면 <see cref="BaseKeyPlanItem.Base"/>가 있고, 없으면 <see cref="BaseKeyPlanItem.Problem"/>에 이유가 있다.</returns>
    public BaseKeyPlanItem? PlanBaseFor(string subToolUuid)
    {
        var tool = _read.Tools.FirstOrDefault(tool => tool.Groups.Any(group => group.SubTools.Any(subTool => subTool.Uuid == subToolUuid)));
        var group = tool?.Groups.First(group => group.SubTools.Any(subTool => subTool.Uuid == subToolUuid));
        if (tool is null || group is null || group.SubTools.Any(subTool => KeyValueTable.FindBaseKey(subTool.ShortcutKey) is not null))
        {
            return null;
        }

        var plan = BaseKeyPlanner.Plan(_read, _menuKeys, [group.Uuid]);
        return plan.Items.FirstOrDefault() ?? new BaseKeyPlanItem(tool.Name, group, null, plan.Problem);
    }

    /// <summary>
    /// 도구나 그룹으로 바꾸는 키 하나(FR-052). 단축키는 조합키 없는 키이고 메뉴 명령, 자동 동작과 겹치지 않아야 한다.
    /// 다른 도구, 그룹, 서브툴과 같은 키는 사용자가 번갈아 고르려고 둔 것으로 보고 보낸다.
    /// 목록에 그 도구나 그룹이 없으면 null.
    /// </summary>
    public SwitchResult? BuildSwitch(SwitchTarget target)
    {
        var found = target.Kind == SwitchKind.Tool
            ? _read.Tools.Where(tool => tool.Uuid == target.Uuid).Select(tool => (tool.Name, tool.ShortcutKey)).FirstOrDefault()
            : _groups.Where(group => group.Uuid == target.Uuid).Select(group => (group.Name, group.ShortcutKey)).FirstOrDefault();
        if (found.Name is null)
        {
            return null;
        }

        var key = found.ShortcutKey;
        var name = KeyValueTable.NameOf(key);
        var virtualKey = KeyValueTable.VirtualKeyOf(key);
        var problem = key == 0 ? Ui.Get("switch.problem.noKey")
            : virtualKey is null ? Ui.Format("switch.problem.unknownKey", name)
            : _menuKeys?.Contains(name) == true ? Ui.Format("switch.problem.menuOverlap", name)
            : "";
        var others = key == 0 ? []
            : _read.KeyUsers.Where(user => user.Key == key && user.Uuid != target.Uuid).Select(user => user.Name).Distinct().ToList();
        var keys = problem == "" && virtualKey is { } value
            ? new KeySequence(found.Name, [value]) { LinkType = target.TypeName, TargetUuid = target.Uuid, Shared = others.Count > 0 }
            : null;
        var sharedNotice = others.Count > 0 ? Ui.Format("switch.shared", name, string.Join(", ", others)) : "";
        return new SwitchResult(target, found.Name, key != 0, keys, problem, sharedNotice);
    }

    /// <param name="targetUuid">고르려는 서브툴의 고유 ID.</param>
    public SequenceResult Build(string targetUuid)
    {
        foreach (var group in _groups)
        {
            var target = group.SubTools.ToList().FindIndex(subTool => subTool.Uuid == targetUuid);
            if (target >= 0)
            {
                var (start, problem) = FindBase(group);
                return start is null
                    ? new SequenceResult(null, null, problem)
                    : new SequenceResult(Build(group.SubTools, start, target), start, "");
            }
        }

        return new SequenceResult(null, null, Ui.Get("sequence.missing"));
    }

    /// <param name="start">이동을 시작하는 서브툴. 아직 파일에 적지 않은 계획이어도 된다.</param>
    /// <param name="target">고르려는 서브툴의 그룹 안 순서.</param>
    public static KeySequence Build(IReadOnlyList<SubTool> subTools, BaseSubTool start, int target)
    {
        // 그룹의 끝에서 반대쪽 끝으로 이어지므로 앞뒤 중 가까운 쪽으로 간다. 거리가 같으면 앞으로 간다
        var forward = (target - start.Index + subTools.Count) % subTools.Count;
        var backward = subTools.Count - forward;
        var moves = forward <= backward
            ? Enumerable.Repeat(KeySequence.Period, forward)
            : Enumerable.Repeat(KeySequence.Comma, backward);
        return new KeySequence(subTools[target].Name, [start.Key.VirtualKey, .. moves])
        {
            LinkType = "subTool",
            TargetUuid = subTools[target].Uuid,
        };
    }
}

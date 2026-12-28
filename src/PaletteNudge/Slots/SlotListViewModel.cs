using System.ComponentModel;
using PaletteNudge.Features;
using PaletteNudge.Logging;
using PaletteNudge.Presets;
using PaletteNudge.Relay;
using PaletteNudge.Settings;
using PaletteNudge.Tools;
using PaletteNudge.Strings;

namespace PaletteNudge.Slots;

/// <summary>편집할 세트의 슬롯 8개와 바로 실행 키 8줄의 상태. 앱이 받는 키는 서로 겹칠 수 없지만, 같은 서브툴을 여러 칸에 연결할 수는 있다.</summary>
internal sealed class SlotListViewModel : INotifyPropertyChanged
{
    public const int SlotCount = 8;

    private readonly ILog _log;

    /// <summary>기준 키 지정을 이미 요청한 그룹. 한 그룹의 서브툴을 이어서 연결할 때마다 다시 묻지 않는다.</summary>
    private readonly HashSet<string> _requestedGroups = [];
    private readonly SlotHistory _history = new();
    private FeatureDb _features = FeatureDb.BuiltIn;

    /// <summary>사용자의 CSP 단축키. 단축키 파일을 읽기 전에는 CSP 기본 단축키를 쓴다.</summary>
    private FeatureKeys _featureKeys = FeatureKeys.ForWindows(null);

    /// <summary>마지막으로 읽은 도구 정보로 만든 계산기. 아직 읽지 못했으면 null.</summary>
    private KeySequenceBuilder? _builder;

    /// <summary>CSP 단축키와의 겹침 확인. 아직 읽지 못했으면 null.</summary>
    private ShortcutConflictChecker? _checker;
    private SlotTester? _tester;
    private bool _isCspMissing;

    /// <summary>세트마다 하나씩 있는 세트 키의 입력칸.</summary>
    private IReadOnlyList<KeyInput> _setKeys = [];

    /// <summary>연결을 마지막으로 확인할 때 앱이 받던 키.</summary>
    private IReadOnlySet<int> _checkedKeys = new HashSet<int>();

    /// <param name="saved">저장된 바로 실행 키. 슬롯은 비어 있고 <see cref="ApplyLinks"/>로 채운다.</param>
    public SlotListViewModel(IReadOnlyList<SlotSettings?> saved, ILog log)
    {
        _log = log;
        var rows = new List<DirectKeyRow>();
        for (var number = 1; number <= SlotCount; number++)
        {
            // 설정 파일을 직접 고쳐 빈 항목, 쓸 수 없는 키, 겹치는 키가 들어 있을 수 있다. 그런 줄은 비워 둔다
            var slot = saved.FirstOrDefault(slot => slot?.No == number);
            var key = slot?.Key?.Vk;
            var isUsable = key is { } value && SlotKeyRules.FindProblem(value) is null && rows.All(row => row.Key.VirtualKey != value);
            rows.Add(new DirectKeyRow(number, isUsable ? key : null, FindSaved(saved, number), FindProblem));
        }

        DirectKeys = rows;
        Slots = [.. Enumerable.Range(1, SlotCount).Select(number => new SlotRow(number, null))];
        CheckShortcuts();
        foreach (var row in rows)
        {
            row.Key.KeyChanged += OnKeyChanged;
        }

        foreach (var row in Rows)
        {
            row.LabelChanged += (_, _) => Changed?.Invoke(this, EventArgs.Empty);
            Resolve(row, row.Link);
        }

        _checkedKeys = AppKeys;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>저장할 값이 바뀌었다.</summary>
    public event EventHandler? Changed;

    /// <summary>
    /// 기준 키가 없는 그룹의 서브툴을 연결해서, 그 그룹에 남은 기준 키를 지정해야 한다(FR-031, FR-046). 값은 그룹의 고유 ID다.
    /// 남은 키가 없으면 알리지 않고 슬롯 줄에 이유를 보인다.
    /// </summary>
    public event EventHandler<string>? BaseKeyRequested;

    /// <summary>편집할 세트의 슬롯 1~8.</summary>
    public IReadOnlyList<SlotRow> Slots { get; }

    /// <summary>바로 실행 키 1~8. 세트를 바꿔도 그대로다.</summary>
    public IReadOnlyList<DirectKeyRow> DirectKeys { get; }

    /// <summary>연결할 수 있는 칸 모두.</summary>
    private IEnumerable<SlotRow> Rows => Slots.Concat(DirectKeys);

    /// <summary>앱이 받는 키를 지정하는 칸 모두. 같은 키를 두 곳에 쓸 수 없다.</summary>
    private IEnumerable<KeyInput> KeyInputs => DirectKeys.Select(row => row.Key).Concat(_setKeys);

    /// <summary>앱이 받는 키의 가상 키 코드. CSP로 보내면 앱이 다시 받으므로 서브툴의 기준 키로 쓰지 않는다(FR-028).</summary>
    public IReadOnlySet<int> AppKeys => KeyInputs.Select(input => input.VirtualKey).OfType<int>().ToHashSet();

    /// <summary>슬롯이 모두 비어 있으면 연결하라는 안내(FR-044). 아니면 빈 문자열.</summary>
    public string EmptyHintText => Slots.All(slot => slot.Link is null) ? Ui.Get("slots.emptyHint") : "";

    /// <summary>CSP를 찾지 못했을 때 슬롯 영역 위에 보일 안내(FR-044). 찾았거나 찾는 중이면 빈 문자열.</summary>
    public string CspNoticeText => _isCspMissing ? Ui.Get("slots.cspMissing") : "";

    /// <summary>도구 정보를 읽지 못해 서브툴을 고를 수 없을 때 보일 안내(FR-044). CSP를 찾지 못했으면 그 안내만 보인다.</summary>
    public string ToolsNoticeText => !_isCspMissing && _builder is null ? Ui.Get("slots.toolsNotRead") : "";

    /// <summary>CSP를 찾았는지 알린다. 찾는 중에는 찾지 못한 것으로 보지 않는다.</summary>
    public void UseCspMissing(bool isMissing)
    {
        if (isMissing != _isCspMissing)
        {
            _isCspMissing = isMissing;
            NotifyAll();
        }
    }

    /// <summary>세트 키의 입력칸을 알린다. 세트를 더하거나 지웠을 때, 세트 키나 세트 이름이 바뀌었을 때 부른다.</summary>
    public void UseSetKeys(IReadOnlyList<KeyInput> inputs)
    {
        _setKeys = inputs;
        var isChanged = !_checkedKeys.SetEquals(AppKeys);
        CheckKeys();
        if (isChanged)
        {
            Changed?.Invoke(this, EventArgs.Empty);
        }

        NotifyAll();
    }

    /// <summary>저장한 연결을 지금 도구 정보와 단축키로 확인한 칸 8개. 화면의 칸은 바꾸지 않는다.</summary>
    public IReadOnlyList<SlotRow> Read(IReadOnlyList<SlotSettings> saved) =>
    [
        .. Enumerable.Range(1, SlotCount).Select(number =>
        {
            var link = FindSaved(saved, number);
            var row = new SlotRow(number, link);
            Resolve(row, link);
            return row;
        }),
    ];

    /// <summary>기능 DB와, 다시 읽은 사용자의 CSP 단축키로 기능 연결을 다시 확인한다.</summary>
    public void UseFeatures(FeatureDb features, FeatureKeys keys)
    {
        (_features, _featureKeys) = (features, keys);
        foreach (var slot in Rows.Where(slot => slot.Link?.FeatureId is not null))
        {
            Resolve(slot, slot.Link);
        }

        NotifyAll();
    }

    /// <summary>슬롯에 연결하지 않고 쓸 기능의 키 순서와, 보낼 수 없으면 그 이유.</summary>
    public (KeySequence? Keys, string Problem) FindFeatureKeys(string featureId)
    {
        if (_features.Find(featureId) is not { } item)
        {
            return (null, Ui.Get("link.problem.featureMissing"));
        }

        var (keys, problem) = _featureKeys.ToSequence(item, _features);
        return keys is not null && FindInputUsing(keys) is { } used ? (null, DescribeLoop(used)) : (keys, problem);
    }

    public bool CanLink(ToolTreeItem item) => FindLink(item).Link is not null;

    public bool CanLink(FeatureRow row) => FindLink(row).Link is not null;

    /// <summary>서브툴이나 도구·그룹을 칸에 연결한다. 다음 실행부터 쓴다(FR-004, FR-042).</summary>
    /// <returns>연결할 수 없는 이유. 연결했으면 빈 문자열.</returns>
    public string Link(SlotRow slot, ToolTreeItem item) => Link(slot, FindLink(item));

    /// <summary>기능을 칸에 연결한다. 다음 실행부터 쓴다(FR-004, D17).</summary>
    /// <returns>연결할 수 없는 이유. 연결했으면 빈 문자열.</returns>
    public string Link(SlotRow slot, FeatureRow row) => Link(slot, FindLink(row));

    private string Link(SlotRow slot, (SlotLink? Link, string Problem) found)
    {
        if (found.Link is { } link)
        {
            Link(slot, link);
        }

        return found.Problem;
    }

    private void Link(SlotRow slot, SlotLink link)
    {
        // 이미 같은 것에 연결했으면 사용자가 정한 표시 이름을 지키도록 그대로 둔다
        var isNew = (link.SubToolUuid, link.Combination, link.Switch, link.FeatureId)
            != (slot.Link?.SubToolUuid, slot.Link?.Combination, slot.Link?.Switch, slot.Link?.FeatureId);
        if (isNew)
        {
            ChangeLinks([(slot, link)]);
        }

        // 같은 칸에 같은 서브툴을 다시 연결하면 다시 묻는다. 지난번에 첫 설정 도움을 닫았을 수 있다
        RequestBaseKey(link, asksAgain: !isNew);
    }

    /// <param name="asksAgain">이 그룹을 이미 물었어도 다시 묻는지.</param>
    private void RequestBaseKey(SlotLink link, bool asksAgain)
    {
        if (link.SubToolUuid is { } uuid && _builder?.PlanBaseFor(uuid) is { Base: not null } planned
            && (_requestedGroups.Add(planned.Group.Uuid) || asksAgain))
        {
            BaseKeyRequested?.Invoke(this, planned.Group.Uuid);
        }
    }

    /// <summary>서브툴들을 순서대로 빈 칸에 1번부터 넣는다. 연결된 칸은 건너뛰고, 한 번에 되돌린다(ui-ux FR-042).</summary>
    /// <returns>넣은 개수. 연결할 수 없는 항목이 있으면 아무것도 넣지 않고 그 이유를 돌려준다.</returns>
    public (int Count, string Problem) LinkAll(IReadOnlyList<ToolTreeItem> subTools)
    {
        var found = subTools.Select(FindLink).ToList();
        if (found.FirstOrDefault(item => item.Link is null).Problem is { } problem)
        {
            return (0, problem);
        }

        var changes = Slots.Where(slot => slot.Link is null).Zip(found, (slot, item) => (slot, item.Link)).ToList();
        ChangeLinks(changes);
        foreach (var (_, link) in changes)
        {
            RequestBaseKey(link!, asksAgain: false);
        }

        return (changes.Count, "");
    }

    /// <summary>두 칸의 연결을 표시 이름, 설명과 함께 맞바꾼다(ui-ux FR-042).</summary>
    public void Swap(SlotRow first, SlotRow second) => ChangeLinks([(first, second.Link), (second, first.Link)]);

    public void Unlink(SlotRow slot) => ChangeLinks([(slot, null)]);

    public bool CanUndo => !_history.IsEmpty;

    /// <summary>슬롯의 마지막 연결 변경을 되돌린다. 바로 실행 키의 연결은 되돌리지 않는다. 편집할 세트를 바꾸면 기록이 비워진다(ui-ux FR-042).</summary>
    public void Undo() => ChangeLinks(_history.Pop(), isUndo: true);

    /// <summary>슬롯 줄의 시험 전송에 쓸 부품을 정한다.</summary>
    public void UseTester(SlotTester tester)
    {
        _tester = tester;
        tester.TestingChanged += (_, _) =>
        {
            foreach (var slot in Rows)
            {
                slot.SetTesting(tester.Testing);
            }
        };
    }

    /// <summary>슬롯을 시험 전송하거나, 시험 중인 슬롯이면 취소한다. 시험 부품이 없으면 아무것도 하지 않는다.</summary>
    public Task TestAsync(SlotRow slot) => _tester?.TestAsync(slot) ?? Task.CompletedTask;

    /// <summary>다시 읽은 도구 정보로 연결을 확인하고 키 순서를 다시 계산한다.</summary>
    /// <param name="builder">읽지 못했으면 null.</param>
    public void UseTools(KeySequenceBuilder? builder)
    {
        _builder = builder?.WithAppKeys(AppKeys);
        var isRenamed = false;
        foreach (var slot in Rows)
        {
            var name = slot.Link?.Name;
            Resolve(slot, slot.Link);
            isRenamed |= slot.Link?.Name != name;
        }

        if (isRenamed)
        {
            Changed?.Invoke(this, EventArgs.Empty);
        }

        NotifyAll();
    }

    /// <summary>다시 읽은 CSP 단축키와 앱이 받는 키가 겹치는지 다시 확인한다. 겹쳐도 막거나 지우지 않고 알린다(FR-002).</summary>
    /// <param name="checker">읽지 못했으면 null.</param>
    public void UseShortcuts(ShortcutConflictChecker? checker)
    {
        _checker = checker;
        CheckShortcuts();
    }

    /// <summary>바로 실행 키를 저장할 값. 키와 연결이 모두 있는 줄만 넣는다(FR-001).</summary>
    public IReadOnlyList<SlotSettings> DirectKeysToSettings() =>
    [
        .. DirectKeys.Where(row => row.IsReady).Select(row => new SlotSettings { No = row.Number, Key = row.Key.ToSettings(), Link = ToSettings(row.Link!) }),
    ];

    /// <summary>슬롯 8개의 연결을 저장할 값(preset FR-011).</summary>
    public IReadOnlyList<SlotSettings> LinksToSettings() =>
    [
        .. Slots.Select(slot => new SlotSettings { No = slot.Number, Link = slot.Link is { } link ? ToSettings(link) : null }),
    ];

    /// <summary>저장한 연결로 슬롯 8개의 연결을 바꾼다. 빠진 슬롯은 비운다. 바로 실행 키는 그대로 둔다(preset FR-012).</summary>
    public void ApplyLinks(IReadOnlyList<SlotSettings> saved)
    {
        var isChanged = false;
        foreach (var slot in Slots)
        {
            var before = slot.Link;
            Resolve(slot, FindSaved(saved, slot.Number));
            isChanged |= slot.Link != before;
        }

        _history.Clear();
        if (isChanged)
        {
            Changed?.Invoke(this, EventArgs.Empty);
        }

        NotifyAll();
    }

    /// <summary>저장한 연결을 이 앱이 읽을 수 있는지. 대상이 CSP에 있는지는 보지 않는다.</summary>
    internal static bool IsUsable(SlotLinkSettings saved) => FromSettings(saved) is not null;

    private static SlotLink? FromSettings(SlotLinkSettings saved)
    {
        var link = saved switch
        {
            { Type: SlotLinkSettings.SubToolType, SubtoolUuid: not "" } => SlotLink.Create(saved.SubtoolUuid, saved.SubtoolName),
            { Type: SlotLinkSettings.ToolType, SubtoolUuid: not "" } =>
                SlotLink.Create(new SwitchTarget(SwitchKind.Tool, saved.SubtoolUuid), saved.SubtoolName),
            { Type: SlotLinkSettings.GroupType, SubtoolUuid: not "" } =>
                SlotLink.Create(new SwitchTarget(SwitchKind.Group, saved.SubtoolUuid), saved.SubtoolName),
            { Type: SlotLinkSettings.FeatureType, FeatureId: not "" } => SlotLink.CreateFeature(saved.FeatureId, saved.SubtoolName),
            { Type: SlotLinkSettings.KeysType } when KeyCombination.Parse(saved.Keys, out _) is { } keys => SlotLink.Create(keys),
            _ => null,
        };
        return link is null ? null : (link with { Description = saved.Description }).WithLabel(saved.Label);
    }

    // 설정 파일을 직접 고쳐 빈 항목이 들어 있을 수 있다
    private static SlotLink? FindSaved(IReadOnlyList<SlotSettings?> saved, int number) =>
        saved.FirstOrDefault(item => item?.No == number)?.Link is { } target ? FromSettings(target) : null;

    private static SlotLinkSettings ToSettings(SlotLink link) => new()
    {
        Type = link switch
        {
            { Switch.Kind: SwitchKind.Tool } => SlotLinkSettings.ToolType,
            { Switch.Kind: SwitchKind.Group } => SlotLinkSettings.GroupType,
            { FeatureId: not null } => SlotLinkSettings.FeatureType,
            { Combination: not null } => SlotLinkSettings.KeysType,
            _ => SlotLinkSettings.SubToolType,
        },
        Label = link.Label,
        Description = link.Description,
        SubtoolUuid = link.TargetUuid ?? "",
        SubtoolName = link.Combination is null ? link.Name : "",
        Keys = link.Combination?.Text ?? "",
        FeatureId = link.FeatureId ?? "",
    };

    private (SlotLink? Link, string Problem) FindLink(FeatureRow row) =>
        row.Keys is not { } keys ? (null, Ui.Format("link.guide.noBaseKey", row.Name, row.Detail))
        : FindInputUsing(keys) is { } used ? (null, DescribeLoop(used))
        : (SlotLink.CreateFeature(row.Item.Id, row.Name), "");

    private (SlotLink? Link, string Problem) FindLink(ToolTreeItem item) => item switch
    {
        { SubToolUuid: { } uuid } when item.Keys is not null || _builder?.PlanBaseFor(uuid) is not null => (SlotLink.Create(uuid, item.Name), ""),
        { Switch: { } target } when _builder?.BuildSwitch(target) is { } result => FindSwitchLink(result),
        _ => (null, Ui.Format("link.guide.noBaseKey", item.Name, item.Detail)),
    };

    private (SlotLink? Link, string Problem) FindSwitchLink(SwitchResult result) =>
        result.Keys is not { } keys ? (null, Ui.Format("link.guide.noBaseKey", result.Target.DisplayName(result.Name), result.Problem))
        : FindInputUsing(keys.VirtualKeys[0]) is { } used ? (null, DescribeLoop(used))
        : (SlotLink.Create(result.Target, result.Name), "");

    /// <summary>이 키를 보내면 앱이 다시 받게 되는 칸. 수정키가 있으면 앱이 받지 않는다.</summary>
    private KeyInput? FindInputUsing(KeyCombination keys) => keys.HasModifier ? null : FindInputUsing(keys.VirtualKey);

    private KeyInput? FindInputUsing(int virtualKey) => KeyInputs.FirstOrDefault(input => input.VirtualKey == virtualKey);

    /// <summary>기능의 단계 중 수정키 없이 보내는 키를 받는 칸(shortcut-mapping FR-003).</summary>
    private KeyInput? FindInputUsing(KeySequence feature) =>
        KeyInputs.FirstOrDefault(input => input.VirtualKey is { } key && SendsUnmodified(feature, key));

    private static bool SendsUnmodified(KeySequence feature, int virtualKey) =>
        feature.Steps.Any(step => step.Modifiers.Count == 0 && step.VirtualKeys.Contains((ushort)virtualKey));

    private static string DescribeLoop(KeyInput used) =>
        used is PresetRow ? Ui.Format("link.problem.loopSet", used.Title) : Ui.Format("link.problem.loop", used.Title);

    private void OnKeyChanged(object? sender, EventArgs e)
    {
        CheckKeys();
        Changed?.Invoke(this, EventArgs.Empty);
        NotifyAll();
    }

    /// <summary>앱이 받는 키와 겹쳐 막아 둔 연결이 풀리거나 새로 막힐 수 있어 다시 확인한다. 기준 키로 쓰던 단축키도 마찬가지다.</summary>
    private void CheckKeys()
    {
        _checkedKeys = AppKeys;
        _builder = _builder?.WithAppKeys(_checkedKeys);
        foreach (var slot in Rows)
        {
            Resolve(slot, slot.Link);
        }

        CheckShortcuts();
    }

    /// <summary>사용자의 조작 하나로 칸들의 연결을 바꾸고 한 단계로 기록한다. 저장은 모두 바꾼 뒤에 한 번 알린다.</summary>
    private void ChangeLinks(IReadOnlyList<(SlotRow Slot, SlotLink? Link)> changes, bool isUndo = false)
    {
        var before = new List<(SlotRow Slot, SlotLink? Link)>();
        foreach (var (slot, link) in changes)
        {
            var old = slot.Link;
            if (ChangeLink(slot, link))
            {
                before.Add((slot, old));
            }
        }

        var undoable = before.Where(change => change.Slot is not DirectKeyRow).ToList();
        if (undoable.Count > 0 && !isUndo)
        {
            _history.Push(undoable);
        }

        if (before.Count > 0)
        {
            Changed?.Invoke(this, EventArgs.Empty);
        }

        // 되돌린 결과가 지금과 같아도 되돌릴 수 있는지는 바뀐다
        NotifyAll();
    }

    /// <returns>연결이 바뀌었으면 true.</returns>
    private bool ChangeLink(SlotRow slot, SlotLink? link)
    {
        var before = slot.Link;
        Resolve(slot, link);
        if (slot.Link == before)
        {
            return false;
        }

        _log.Write("link", new
        {
            row = slot is DirectKeyRow ? "directKey" : "slot",
            number = slot.Number,
            before = before?.Name,
            after = slot.Link?.Name,
            type = slot.Link?.TypeName,
            uuid = slot.Link?.TargetUuid ?? slot.Link?.FeatureId,
            shared = slot.Keys?.Shared,
        });
        return true;
    }

    private void Resolve(SlotRow slot, SlotLink? link)
    {
        if (link is null)
        {
            slot.SetLink(null, null, "");
        }
        else if (link.Combination is { } keys)
        {
            // 앞서 저장한 키 조합 연결은 계속 보내지만 새로 만들 수 없으므로 기능으로 바꾸라고 알린다(D17)
            var used = FindInputUsing(keys);
            slot.SetLink(link, used is null ? keys.ToSequence() : null, used is null ? "" : DescribeLoop(used), Ui.Get("link.notice.useFeature"));
        }
        else if (link.FeatureId is { } id)
        {
            ResolveFeature(slot, link, id);
        }
        else if (_builder is null)
        {
            slot.SetLink(link, null, Ui.Get("link.problem.notRead"));
        }
        else if (link.Switch is { } target)
        {
            ResolveSwitch(slot, link, _builder.BuildSwitch(target));
        }
        else if (_builder.Find(link.SubToolUuid!) is not { } subTool)
        {
            // 잠시 숨긴 서브툴일 수 있으므로 연결을 지우지 않는다
            slot.SetLink(link, null, Ui.Get("link.problem.missing"));
        }
        else
        {
            var result = _builder.Build(subTool.Uuid);
            var problem = result.Problem == "" ? ""
                : _builder.PlanBaseFor(subTool.Uuid) switch
                {
                    { Base: { } planned } => Ui.Format("link.problem.needsBaseKey", planned.Key.Name),
                    { } item => Ui.Format("link.problem.cannotAssign", item.Problem),
                    null => result.Problem,
                };
            slot.SetLink(link.WithName(subTool.Name), result.Keys, problem);
        }
    }

    private void ResolveFeature(SlotRow slot, SlotLink link, string id)
    {
        if (_features.Find(id) is not { } item)
        {
            // 기능 DB를 바꿨다 되돌릴 수 있으므로 연결을 지우지 않는다
            slot.SetLink(link, null, Ui.Get("link.problem.featureMissing"));
            return;
        }

        var (sequence, problem) = _featureKeys.ToSequence(item, _features);
        var used = sequence is null ? null : FindInputUsing(sequence);
        problem = sequence is null ? Ui.Format("link.problem.cannotSend", problem)
            : used is null ? ""
            : DescribeLoop(used);
        var notice = problem == "" && _featureKeys.UsesDefaults ? Ui.Get("features.usesDefaults") : "";
        slot.SetLink(link.WithName(item.Name), problem == "" ? sequence : null, problem, notice);
    }

    /// <param name="result">목록에 그 도구나 그룹이 없으면 null.</param>
    private void ResolveSwitch(SlotRow slot, SlotLink link, SwitchResult? result)
    {
        if (result is null)
        {
            // 잠시 지웠다 되돌릴 수 있으므로 연결을 지우지 않는다
            slot.SetLink(link, null, Ui.Get("link.problem.switchMissing"));
            return;
        }

        var used = result.Keys is { } keys ? FindInputUsing(keys.VirtualKeys[0]) : null;
        var problem = result.Problem != "" ? Ui.Format("link.problem.cannotSwitch", result.Problem)
            : used is null ? ""
            : DescribeLoop(used);
        slot.SetLink(link.WithName(result.Name), problem == "" ? result.Keys : null, problem, problem == "" ? result.SharedNotice : "");
    }

    private void CheckShortcuts()
    {
        foreach (var input in KeyInputs)
        {
            var (conflict, notice) = input.VirtualKey is not { } key ? (null, "")
                : _checker is null ? (null, ShortcutConflictChecker.NotReadNotice)
                : _checker.Check(key);
            input.SetCspCheck(conflict ?? "", notice);
        }
    }

    /// <summary>이 칸에 쓸 수 없는 키면 이유, 쓸 수 있으면 null.</summary>
    internal string? FindProblem(KeyInput input, int virtualKey)
    {
        if (SlotKeyRules.FindProblem(virtualKey) is { } problem)
        {
            return problem;
        }

        var name = SlotKeyRules.NameOf(virtualKey);
        return KeyInputs.FirstOrDefault(other => other != input && other.VirtualKey == virtualKey) is { } used
            ? Ui.Format("slotKey.problem.used", name, used.Title)
            : Rows.FirstOrDefault(other => SendsAlone(other, virtualKey)) is { } linked
                ? Ui.Format("slotKey.problem.linkedKey", name, linked.Title)
                : null;
    }

    /// <summary>이 칸이 조합키 없이 이 키를 보내는지. 그 키를 앱이 받으면 보낸 키를 다시 받는다.</summary>
    private static bool SendsAlone(SlotRow slot, int virtualKey) =>
        slot.Link?.Combination is { HasModifier: false } keys ? keys.VirtualKey == virtualKey
        : slot.Link?.FeatureId is not null ? slot.Keys is { } feature && SendsUnmodified(feature, virtualKey)
        : slot.Link?.Switch is not null && slot.Keys?.VirtualKeys is [var key] && key == virtualKey;

    // 이름이 비어 있으면 모든 속성이 바뀐 것으로 본다
    private void NotifyAll() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
}

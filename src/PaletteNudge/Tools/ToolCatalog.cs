using System.Diagnostics;
using System.IO;
using PaletteNudge.Csp;
using PaletteNudge.Logging;
using PaletteNudge.Slots;

namespace PaletteNudge.Tools;

/// <summary>읽은 도구 목록을 들고 있다가 파일이 바뀌거나 요청을 받으면 다시 읽는다(FR-030). 한 스레드에서만 부른다.</summary>
/// <param name="keepOriginal">
/// 처음 상태의 단축키 파일을 보관한다. 이미 보관했으면 아무것도 하지 않는다(settings-storage FR-015).
/// 앱이 켜진 채로 CSP의 버전이 바뀔 수 있어, 읽을 때마다 목록이 바뀌었다고 알리기 전에 부른다.
/// </param>
internal sealed class ToolCatalog(ILog log, Func<string, bool>? keepOriginal = null)
{
    private string? _folder;
    private (DateTime?, DateTime?) _fileTimes;
    private int _lastRequest;
    private IReadOnlySet<int> _appKeys = new HashSet<int>();

    /// <summary>이 폴더에서 처음 읽은 서브툴의 고유 ID. 아직 읽지 못했으면 null.</summary>
    private HashSet<string>? _firstSubTools;
    private readonly HashSet<string> _newSubTools = [];

    /// <summary>목록이나 상태가 바뀌었다.</summary>
    public event EventHandler? Changed;

    /// <summary>마지막으로 읽은 결과.</summary>
    public ToolReadResult Result { get; private set; } = ToolReadResult.Empty;

    public IReadOnlyList<Tool> Tools => Result.Tools;

    /// <summary>처음 읽은 뒤에 CSP에 새로 생긴 서브툴의 고유 ID. 앱이 끝나거나 폴더를 바꿀 때까지 남는다(ui-ux FR-042).</summary>
    public IReadOnlySet<string> NewSubTools => _newSubTools;

    /// <summary>메뉴 명령과 자동 동작이 수정키 없이 쓰는 키의 이름. 읽지 못했으면 null.</summary>
    public IReadOnlySet<string>? MenuKeys { get; private set; }

    /// <summary>메뉴 명령과 자동 동작이 수정키 없이 쓰는 키의 이름과 그 명령. 읽지 못했으면 null.</summary>
    public IReadOnlyDictionary<string, string>? MenuCommands { get; private set; }

    /// <summary>메뉴 명령과 자동 동작에 지정된 모든 단축키. 기능 DB의 단축키를 찾는 데 쓴다. 읽지 못했으면 null.</summary>
    public IReadOnlyList<MenuShortcut>? MenuShortcuts { get; private set; }

    /// <summary>그룹 안에서 앞뒤 서브툴로 가는 CSP의 단축키. 단축키를 읽지 못했으면 CSP의 기본 단축키다.</summary>
    public SubToolStepKeys StepKeys { get; private set; } = SubToolStepKeys.Default;

    /// <summary>앱이 바로 실행 키와 세트 키로 받는 키 중 앱이 서브툴을 고를 때 CSP로 보내는 단축키이기도 한 것의 가상 키 코드. 이런 키는 보내지 않는다(FR-028).</summary>
    public IReadOnlySet<int> OverlappingAppKeys { get; private set; } = new HashSet<int>();

    /// <summary>화면색 추출 단축키의 상태. 도구 정보를 아직 읽지 못했으면 null.</summary>
    public ColorPickKey? ColorKey { get; private set; }

    /// <summary>마지막으로 읽는 데 성공한 시각.</summary>
    public DateTime? LastReadAt { get; private set; }

    public bool IsReading { get; private set; }

    /// <summary>마지막 읽기에 실패했거나 읽을 파일이 없다. 앞서 읽은 목록은 남아 있을 수 있다.</summary>
    public bool HasFailed { get; private set; }

    /// <summary>앱이 받는 키를 정한다. 기준 키로 쓸 수 있는 단축키가 달라질 때만 목록이 바뀌었다고 알린다.</summary>
    /// <param name="appKeys">바로 실행 키와 세트 키의 가상 키 코드.</param>
    public void UseAppKeys(IReadOnlySet<int> appKeys)
    {
        _appKeys = appKeys;
        var before = OverlappingAppKeys;
        FindOverlappingAppKeys();
        if (!before.SetEquals(OverlappingAppKeys))
        {
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>읽을 설정 폴더를 정한다. 앞과 다른 폴더면 앞의 목록을 비우고 읽는다.</summary>
    /// <param name="folder">CSP 설정 폴더. 쓸 수 있는 폴더가 없으면 null.</param>
    public async Task UseFolderAsync(string? folder)
    {
        if (folder is not null && folder == _folder)
        {
            return;
        }

        _folder = folder;
        Result = ToolReadResult.Empty;
        StepKeys = SubToolStepKeys.Default;
        FindOverlappingAppKeys();
        _firstSubTools = null;
        _newSubTools.Clear();
        MenuKeys = null;
        MenuCommands = null;
        MenuShortcuts = null;
        ColorKey = null;
        LastReadAt = null;
        await ReloadAsync();
    }

    /// <summary>파일이 바뀌었거나 앞의 읽기에 실패했으면 다시 읽는다.</summary>
    public async Task ReloadIfChangedAsync()
    {
        if (_folder is not null && !IsReading && (HasFailed || FileTimesOf(_folder) != _fileTimes))
        {
            await ReloadAsync();
        }
    }

    public async Task ReloadAsync()
    {
        var request = ++_lastRequest;
        if (_folder is not { } folder)
        {
            IsReading = false;
            HasFailed = true;
            Changed?.Invoke(this, EventArgs.Empty);
            return;
        }

        IsReading = true;
        Changed?.Invoke(this, EventArgs.Empty);
        var start = Stopwatch.GetTimestamp();
        // 읽는 동안 파일이 바뀌면 다음 확인 때 다시 읽도록, 읽기 전의 시각을 기억한다
        var fileTimes = FileTimesOf(folder);
        ToolReadResult? result = null;
        IReadOnlyList<MenuShortcut>? menuShortcuts = null;
        Exception? error = null;
        Exception? menuError = null;
        try
        {
            result = await Task.Run(() => ToolReader.Read(CspSettingsFolder.ToolFilePathIn(folder)));
        }
        catch (Exception e)
        {
            // 도구 정보를 읽지 못해도 다른 기능은 계속 쓸 수 있어야 한다
            error = e;
        }

        if (result is not null && keepOriginal is not null)
        {
            await Task.Run(() => keepOriginal(folder));
        }

        try
        {
            menuShortcuts = await Task.Run(() => MenuShortcutReader.ReadAll(CspSettingsFolder.MenuShortcutPathIn(folder)));
        }
        catch (Exception e)
        {
            // 메뉴 단축키를 몰라도 도구 목록은 쓸 수 있다. 겹침을 확인하지 못했다고 화면에 알린다
            menuError = e;
        }

        var colorKey = await Task.Run(() => ColorPickKey.Read(CspSettingsFolder.MenuShortcutPathIn(folder)));

        // 읽는 동안 다른 폴더로 바뀌었거나 다시 읽기를 눌렀으면 나중 요청의 결과만 쓴다
        if (request != _lastRequest)
        {
            return;
        }

        LogRead(result, error, Stopwatch.GetElapsedTime(start));
        if (result is not null && menuError is not null)
        {
            log.WriteError(nameof(MenuShortcutReader), menuError);
        }

        IsReading = false;
        HasFailed = result is null;
        _fileTimes = fileTimes;
        if (result is not null)
        {
            Result = result;
            StepKeys = SubToolStepKeys.ForWindows(menuShortcuts);
            FindOverlappingAppKeys();
            FindNewSubTools(result);
            var menuCommands = menuShortcuts is null ? null : MenuShortcutReader.CommandsOf(menuShortcuts);
            MenuKeys = menuCommands?.Keys.ToHashSet(StringComparer.OrdinalIgnoreCase);
            MenuCommands = menuCommands;
            MenuShortcuts = menuShortcuts;
            ColorKey = colorKey;
            LastReadAt = DateTime.Now;
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void FindOverlappingAppKeys() => OverlappingAppKeys = Result.UsedKeys
        .Select(KeyValueTable.VirtualKeyOf)
        .OfType<ushort>()
        .Concat(new[] { StepKeys.Previous, StepKeys.Next }.OfType<KeyCombination>().Where(keys => !keys.HasModifier).Select(keys => keys.VirtualKey))
        .Select(key => (int)key)
        .Where(_appKeys.Contains)
        .ToHashSet();

    private void FindNewSubTools(ToolReadResult result)
    {
        var uuids = result.Tools.SelectMany(tool => tool.Groups).SelectMany(group => group.SubTools).Select(subTool => subTool.Uuid);
        if (_firstSubTools is null)
        {
            _firstSubTools = [.. uuids];
        }
        else
        {
            _newSubTools.UnionWith(uuids.Where(uuid => !_firstSubTools.Contains(uuid)));
        }
    }

    private void LogRead(ToolReadResult? result, Exception? error, TimeSpan elapsed)
    {
        // 읽을 수 있을 때까지 되풀이해서 시도하므로 이어지는 실패는 처음 한 번만 남긴다
        if (error is not null && HasFailed)
        {
            return;
        }

        var groups = result?.Tools.SelectMany(tool => tool.Groups).ToList();
        log.Write("read", new
        {
            ok = result is not null,
            groups = groups?.Count,
            subTools = groups?.Sum(group => group.SubTools.Count),
            ms = Math.Round(elapsed.TotalMilliseconds, 3),
        });
        if (error is not null)
        {
            log.WriteError(nameof(ToolReader), error);
        }
        else if (result is { HasBrokenLinks: true })
        {
            log.Write("error", new { call = nameof(ToolReader), code = "BrokenLinks" });
        }
    }

    private static (DateTime?, DateTime?) FileTimesOf(string folder) =>
        (FileTimeOf(CspSettingsFolder.ToolFilePathIn(folder)), FileTimeOf(CspSettingsFolder.MenuShortcutPathIn(folder)));

    private static DateTime? FileTimeOf(string path)
    {
        try
        {
            return File.GetLastWriteTimeUtc(path);
        }
        catch (Exception e) when (SafeRead.IsFailure(e))
        {
            return null;
        }
    }
}

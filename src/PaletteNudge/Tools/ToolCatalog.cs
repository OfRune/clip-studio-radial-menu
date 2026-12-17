using System.Diagnostics;
using System.IO;
using PaletteNudge.Csp;
using PaletteNudge.Logging;

namespace PaletteNudge.Tools;

/// <summary>읽은 도구 목록을 들고 있다가 파일이 바뀌거나 요청을 받으면 다시 읽는다(FR-030). 한 스레드에서만 부른다.</summary>
internal sealed class ToolCatalog(LogService log)
{
    private string? _path;
    private DateTime? _fileTime;
    private int _lastRequest;

    /// <summary>목록이나 상태가 바뀌었다.</summary>
    public event EventHandler? Changed;

    public IReadOnlyList<Tool> Tools { get; private set; } = [];

    /// <summary>마지막으로 읽는 데 성공한 시각.</summary>
    public DateTime? LastReadAt { get; private set; }

    public bool IsReading { get; private set; }

    /// <summary>마지막 읽기에 실패했거나 읽을 파일이 없다. 앞서 읽은 목록은 남아 있을 수 있다.</summary>
    public bool HasFailed { get; private set; }

    /// <summary>읽을 도구 파일을 정한다. 앞과 다른 파일이면 앞의 목록을 비우고 읽는다.</summary>
    /// <param name="path">도구 파일. 쓸 수 있는 파일이 없으면 null.</param>
    public async Task UseFileAsync(string? path)
    {
        if (path is not null && path == _path)
        {
            return;
        }

        _path = path;
        Tools = [];
        LastReadAt = null;
        await ReloadAsync();
    }

    /// <summary>파일이 바뀌었거나 앞의 읽기에 실패했으면 다시 읽는다.</summary>
    public async Task ReloadIfChangedAsync()
    {
        if (_path is not null && !IsReading && (HasFailed || FileTimeOf(_path) != _fileTime))
        {
            await ReloadAsync();
        }
    }

    public async Task ReloadAsync()
    {
        var request = ++_lastRequest;
        if (_path is not { } path)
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
        var fileTime = FileTimeOf(path);
        ToolReadResult? result = null;
        Exception? error = null;
        try
        {
            result = await Task.Run(() => ToolReader.Read(path));
        }
        catch (Exception e)
        {
            // 도구 정보를 읽지 못해도 다른 기능은 계속 쓸 수 있어야 한다
            error = e;
        }

        // 읽는 동안 다른 파일로 바뀌었거나 다시 읽기를 눌렀으면 나중 요청의 결과만 쓴다
        if (request != _lastRequest)
        {
            return;
        }

        LogRead(result, error, Stopwatch.GetElapsedTime(start));
        IsReading = false;
        HasFailed = result is null;
        _fileTime = fileTime;
        if (result is not null)
        {
            Tools = result.Tools;
            LastReadAt = DateTime.Now;
        }

        Changed?.Invoke(this, EventArgs.Empty);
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

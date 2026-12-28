using System.Globalization;
using System.IO;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Channels;

namespace PaletteNudge.Logging;

/// <summary>
/// 동작 로그를 사용자 PC의 파일에 한 줄 JSON으로 쓴다(FR-049). 쓰기는 별도 작업에서 하고, 실패해도 앱은 계속 동작한다.
/// 바로 실행 키가 아닌 키 입력과 그림 파일의 이름은 넣지 않는다.
/// </summary>
internal sealed class LogService : ILog, IDisposable
{
    private const string FilePrefix = "log-";
    private const string FileExtension = ".jsonl";
    private const int MaxFiles = 5;

    /// <summary>파일 하나의 최대 크기. 넘으면 새 파일로 넘어간다(design 8.1절 D9).</summary>
    internal const long MaxFileBytes = 5 * 1024 * 1024;

    /// <summary>쓰기를 기다릴 수 있는 줄 수. 디스크가 막혀 넘치면 새 줄을 버려 메모리가 계속 늘지 않게 한다.</summary>
    private const int MaxPending = 10_000;

    private static readonly TimeSpan ExitTimeout = TimeSpan.FromSeconds(2);

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        // 한글을 로그 파일에서 그대로 읽을 수 있게 한다
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private readonly Channel<Entry> _entries = Channel.CreateBounded<Entry>(
        new BoundedChannelOptions(MaxPending) { SingleReader = true, FullMode = BoundedChannelFullMode.DropWrite });

    private readonly long _maxFileBytes;

    /// <summary>쓰기와 지우기가 같은 파일을 동시에 다루지 않게 한다.</summary>
    private readonly Lock _files = new();

    /// <summary>지금까지 남긴 줄 수. 줄마다 순서 번호로 쓴다.</summary>
    private long _written;

    /// <summary>마지막으로 지울 때까지 남긴 줄 수. 이 번호까지의 줄은 아직 쓰지 않았어도 쓰지 않는다.</summary>
    private long _clearedUpTo;
    private readonly Task _writer;

    public LogService(string folder, long maxFileBytes = MaxFileBytes)
    {
        Folder = folder;
        _maxFileBytes = maxFileBytes;
        _writer = Task.Run(WriteAllAsync);
    }

    public string Folder { get; }

    public static LogService ForCurrentUser() => new(
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "paletteNudge", "logs"));

    /// <inheritdoc />
    public void Write(string kind, object data) =>
        _entries.Writer.TryWrite(new Entry(Interlocked.Increment(ref _written), DateTimeOffset.Now, kind, data));

    /// <inheritdoc />
    public void WriteError(string call, Exception error) =>
        Write("error", new { call, type = error.GetType().Name, code = $"0x{error.HResult:X8}" });

    /// <summary>로그 파일을 모두 지운다. 지우기 전에 남긴 줄은 아직 쓰지 않았어도 버리고, 지운 뒤에 남기는 줄은 새 파일에 쓴다.</summary>
    /// <returns>모두 지웠으면 true. 다른 프로그램이 파일을 쓰고 있는 등으로 하나라도 남았으면 false.</returns>
    public bool Clear()
    {
        lock (_files)
        {
            _clearedUpTo = Interlocked.Read(ref _written);
            if (!Directory.Exists(Folder))
            {
                return true;
            }

            List<FileInfo> files;
            try
            {
                files = FindFiles();
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                return false;
            }

            var cleared = true;
            foreach (var file in files)
            {
                try
                {
                    file.Delete();
                }
                catch (Exception error) when (error is IOException or UnauthorizedAccessException)
                {
                    cleared = false;
                }
            }

            return cleared;
        }
    }

    /// <summary>남은 줄을 쓰고 끝낸다. 디스크가 느려도 앱 종료를 오래 막지 않는다.</summary>
    public void Dispose() => _ = Close(ExitTimeout);

    /// <summary>
    /// 남은 줄을 다 쓸 때까지 기다리며 끝낸다. 시험에서 로그를 읽기 전에 쓴다.
    /// 느린 PC에서는 첫 줄을 쓰는 데 <see cref="ExitTimeout"/>보다 오래 걸릴 수 있다.
    /// </summary>
    /// <returns>제한 시간 안에 남은 줄을 다 썼으면 true.</returns>
    internal bool Close(TimeSpan timeout)
    {
        _entries.Writer.TryComplete();
        return _writer.Wait(timeout);
    }

    private async Task WriteAllAsync()
    {
        await foreach (var entry in _entries.Reader.ReadAllAsync())
        {
            try
            {
                var json = JsonSerializer.SerializeToUtf8Bytes(entry, JsonOptions);
                lock (_files)
                {
                    if (entry.No > _clearedUpTo)
                    {
                        WriteLine(json);
                    }
                }
            }
            catch (Exception)
            {
                // 로그 때문에 앱이 멈추면 안 된다. 이 줄은 버리고 다음 줄에서 다시 시도한다
            }
        }
    }

    private void WriteLine(byte[] json)
    {
        Directory.CreateDirectory(Folder);
        var files = FindFiles();
        var last = files.LastOrDefault();
        if (last is null || last.Length + json.Length + 1 > _maxFileBytes)
        {
            last = new FileInfo(Path.Combine(Folder, $"{FilePrefix}{NumberOf(last) + 1:D6}{FileExtension}"));
        }

        using (var stream = new FileStream(last.FullName, FileMode.Append, FileAccess.Write, FileShare.ReadWrite))
        {
            stream.Write([.. json, (byte)'\n']);
        }

        foreach (var old in FindFiles().SkipLast(MaxFiles))
        {
            old.Delete();
        }
    }

    /// <summary>로그 파일을 오래된 것부터 돌려준다.</summary>
    private List<FileInfo> FindFiles() =>
        new DirectoryInfo(Folder)
            .EnumerateFiles($"{FilePrefix}*{FileExtension}")
            .Where(file => NumberOf(file) > 0)
            .OrderBy(NumberOf)
            .ToList();

    private static int NumberOf(FileInfo? file) =>
        file is not null
        && int.TryParse(file.Name[FilePrefix.Length..^FileExtension.Length], NumberStyles.None, CultureInfo.InvariantCulture, out var number)
            ? number
            : 0;

    private sealed record Entry([property: JsonIgnore] long No, DateTimeOffset Time, string Kind, object Data);
}

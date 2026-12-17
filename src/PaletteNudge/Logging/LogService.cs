using System.Globalization;
using System.IO;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Threading.Channels;

namespace PaletteNudge.Logging;

/// <summary>
/// 동작 로그를 사용자 PC의 파일에 한 줄 JSON으로 쓴다(FR-049). 쓰기는 별도 작업에서 하고, 실패해도 앱은 계속 동작한다.
/// 슬롯 키가 아닌 키 입력과 그림 파일의 이름은 넣지 않는다.
/// </summary>
internal sealed class LogService : IDisposable
{
    private const string FilePrefix = "log-";
    private const string FileExtension = ".jsonl";
    private const int MaxFiles = 5;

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
    private readonly Task _writer;

    public LogService(string folder, long maxFileBytes = 10 * 1024 * 1024)
    {
        Folder = folder;
        _maxFileBytes = maxFileBytes;
        _writer = Task.Run(WriteAllAsync);
    }

    public string Folder { get; }

    public static LogService ForCurrentUser() => new(
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "paletteNudge", "logs"));

    /// <summary>한 줄을 남긴다. 파일에 쓰기를 기다리지 않는다.</summary>
    /// <param name="kind">일의 종류(relay, skip, csp, error 등).</param>
    /// <param name="data">관련 값. 넘긴 뒤에는 바꾸지 않아야 한다.</param>
    public void Write(string kind, object data) => _entries.Writer.TryWrite(new Entry(DateTimeOffset.Now, kind, data));

    /// <summary>실패한 호출의 이름과 오류 코드를 남긴다. 오류 문구에는 파일 이름 같은 값이 섞일 수 있어 넣지 않는다.</summary>
    public void WriteError(string call, Exception error) =>
        Write("error", new { call, type = error.GetType().Name, code = $"0x{error.HResult:X8}" });

    /// <summary>남은 줄을 쓰고 끝낸다. 디스크가 느려도 앱 종료를 오래 막지 않는다.</summary>
    public void Dispose()
    {
        _entries.Writer.TryComplete();
        _writer.Wait(ExitTimeout);
    }

    private async Task WriteAllAsync()
    {
        await foreach (var entry in _entries.Reader.ReadAllAsync())
        {
            try
            {
                WriteLine(JsonSerializer.SerializeToUtf8Bytes(entry, JsonOptions));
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

    private sealed record Entry(DateTimeOffset Time, string Kind, object Data);
}

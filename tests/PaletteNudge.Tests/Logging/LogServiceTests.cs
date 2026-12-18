using System.IO;
using System.Text.Json;
using PaletteNudge.Logging;

namespace PaletteNudge.Tests.Logging;

public sealed class LogServiceTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("paletteNudge-test-").FullName;

    private string Folder => Path.Combine(_root, "logs");

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void 시각과_종류와_값을_한_줄에_하나씩_순서대로_쓴다()
    {
        var before = DateTimeOffset.Now;

        WriteLines(log =>
        {
            log.Write("relay", new { Target = "둥근 펜\n두 줄", Keys = new[] { 49, 190 } });
            log.Write("csp", new { Version = (string?)null });
        });

        var lines = File.ReadAllLines(Assert.Single(Files()));
        Assert.Equal(2, lines.Length);
        Assert.Contains("둥근 펜", lines[0]);
        using var first = JsonDocument.Parse(lines[0]);
        Assert.InRange(first.RootElement.GetProperty("time").GetDateTimeOffset(), before, DateTimeOffset.Now);
        Assert.Equal("relay", first.RootElement.GetProperty("kind").GetString());
        Assert.Equal(190, first.RootElement.GetProperty("data").GetProperty("keys")[1].GetInt32());
        Assert.Contains("\"kind\":\"csp\"", lines[1]);
    }

    [Fact]
    public void 오류는_호출_이름과_코드만_남기고_문구는_남기지_않는다()
    {
        WriteLines(log => log.WriteError("호출", new FileNotFoundException("비밀 그림.clip을 찾을 수 없습니다")));

        var line = Assert.Single(File.ReadAllLines(Assert.Single(Files())));
        Assert.Contains("호출", line);
        Assert.Contains("FileNotFoundException", line);
        Assert.Contains("0x80070002", line);
        Assert.DoesNotContain("비밀 그림", line);
    }

    [Fact]
    public void 다시_실행하면_마지막_파일에_이어_쓴다()
    {
        WriteLines(log => log.Write("csp", 1));
        WriteLines(log => log.Write("csp", 2));

        Assert.Equal(2, File.ReadAllLines(Assert.Single(Files())).Length);
    }

    [Fact]
    public void 크기를_넘으면_새_파일에_쓰고_최근_5개만_남긴다()
    {
        Directory.CreateDirectory(Folder);
        var other = Path.Combine(Folder, "log-메모.jsonl");
        File.WriteAllText(other, "사용자가 둔 파일");

        WriteLines(
            log =>
            {
                for (var i = 1; i <= 12; i++)
                {
                    log.Write("csp", i);
                }
            },
            maxFileBytes: 10);

        Assert.True(File.Exists(other));
        Assert.Equal(
            ["log-000008.jsonl", "log-000009.jsonl", "log-000010.jsonl", "log-000011.jsonl", "log-000012.jsonl"],
            Files().Where(file => file != other).Select(Path.GetFileName));
        Assert.Contains("\"data\":12", File.ReadAllText(Path.Combine(Folder, "log-000012.jsonl")));
    }

    [Fact]
    public void 쓰지_못해도_멈추지_않고_쓸_수_있게_되면_다시_쓴다()
    {
        // 폴더가 있어야 할 자리에 파일이 있으면 쓸 수 없다
        File.WriteAllText(Folder, "");
        WriteLines(log => log.Write("csp", 1));
        File.Delete(Folder);

        WriteLines(log =>
        {
            log.Write("csp", new { Broken = new Action(() => { }) });
            log.Write("csp", 2);
        });

        Assert.Contains("\"data\":2", Assert.Single(File.ReadAllLines(Assert.Single(Files()))));
    }

    [Fact]
    public void 끝낸_뒤에_쓰거나_다시_끝내도_오류가_나지_않는다()
    {
        var log = new LogService(Folder);
        log.Dispose();

        log.Write("csp", 1);
        log.Dispose();

        Assert.False(Directory.Exists(Folder));
    }

    private void WriteLines(Action<LogService> write, long maxFileBytes = 1024)
    {
        var log = new LogService(Folder, maxFileBytes);
        write(log);
        Assert.True(log.Close(TimeSpan.FromSeconds(30)));
    }

    private IEnumerable<string> Files() => Directory.GetFiles(Folder).Order(StringComparer.Ordinal);
}

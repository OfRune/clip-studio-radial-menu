using System.IO;
using System.Text.Encodings.Web;
using System.Text.Json;
using PaletteNudge.Strings;

namespace PaletteNudge.Settings;

/// <summary>설정을 사용자 PC의 JSON 파일에 저장하고 복원한다(FR-014).</summary>
internal sealed class SettingsStore
{
    private const string FileName = "settings.json";

    /// <summary>사용자가 열어 볼 수 있는 JSON 파일의 형식. 세트 내보내기도 같은 형식을 쓴다.</summary>
    internal static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        RespectNullableAnnotations = true,
        WriteIndented = true,
        // 한글 경로를 사용자가 파일에서 그대로 읽을 수 있게 한다. 웹 페이지에 넣는 값이 아니라 안전하다
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private readonly string _path;

    /// <summary>쓸 수 없는 파일을 보관하지도 못했으면 false. 사용자의 설정을 덮어쓰지 않도록 저장하지 않는다.</summary>
    private readonly bool _canSave = true;

    /// <summary>초기화했으면 true. 앱을 끝내면서 하는 저장이 이전 설정을 되살리지 않게 한다.</summary>
    private bool _isReset;

    public SettingsStore(string folder)
    {
        Folder = folder;
        _path = Path.Combine(folder, FileName);
        try
        {
            var read = Read();
            if (read.Version == AppSettings.SupportedVersion)
            {
                Current = read;
                return;
            }

            // 아직 쓰는 사람이 없어 옮기지 않는다. 되살리고 싶으면 보관한 파일을 쓸 수 있다
            IsNew = true;
            var kept = TryKeep("v2");
            _canSave = kept is not null;
            LoadNotice = kept is not null
                ? Ui.Format("settings.oldVersionKept", kept)
                : Ui.Get("settings.oldVersionNotKept");
        }
        catch (Exception e) when (IsFileFailure(e) || e is JsonException)
        {
            IsNew = true;
            var kept = TryKeep("bad");
            _canSave = kept is not null;
            LoadNotice = kept is not null
                ? Ui.Format("settings.badFileKept", kept)
                : Ui.Get("settings.badFileNotKept");
        }
    }

    /// <summary>설정 파일이 있는 폴더.</summary>
    public string Folder { get; }

    public AppSettings Current { get; private set; } = new();

    /// <summary>설정 파일이 없거나 쓸 수 없어 처음 상태로 시작했는지. 이때만 기본 세트를 넣는다(preset FR-061).</summary>
    public bool IsNew { get; private set; }

    /// <summary>시작할 때 사용자에게 알릴 내용. 없으면 빈 문자열.</summary>
    public string LoadNotice { get; } = "";

    public static SettingsStore ForCurrentUser() => new(
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "paletteNudge"));

    /// <summary>설정을 바꾸고 바로 저장한다. 저장하지 못하면 false이고, 바꾼 값은 앱이 켜져 있는 동안만 쓴다.</summary>
    public bool Save(AppSettings settings)
    {
        Current = settings;
        if (_isReset)
        {
            return true;
        }

        if (!_canSave)
        {
            return false;
        }

        try
        {
            Directory.CreateDirectory(Folder);
            // 쓰는 도중 꺼져도 이전 파일이 남도록 임시 파일에 다 쓴 뒤 바꾼다
            var temporary = _path + ".tmp";
            using (var stream = File.Create(temporary))
            {
                JsonSerializer.Serialize(stream, settings, JsonOptions);
                stream.Flush(flushToDisk: true);
            }

            File.Move(temporary, _path, overwrite: true);
            return true;
        }
        catch (Exception e) when (IsFileFailure(e))
        {
            return false;
        }
    }

    /// <summary>
    /// 설정 파일의 이름을 바꿔 보관하고, 이 실행에서는 더 저장하지 않는다. 앱을 다시 시작하면 처음 상태가 된다(FR-055).
    /// 보관하지 못하면 false이고 설정은 그대로다.
    /// </summary>
    public bool TryReset()
    {
        try
        {
            File.Move(_path, Path.Combine(Folder, $"{FileName}.reset-{DateTime.Now:yyyyMMdd-HHmmss-fff}"));
        }
        catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException)
        {
            // 저장한 적이 없으면 보관할 것도 없다
        }
        catch (Exception e) when (IsFileFailure(e))
        {
            return false;
        }

        _isReset = true;
        return true;
    }

    private AppSettings Read()
    {
        byte[] content;
        try
        {
            // File.Exists는 권한이 없어도 false라서, 직접 열어 보고 없는 것과 읽지 못하는 것을 구분한다
            content = File.ReadAllBytes(_path);
        }
        catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException)
        {
            IsNew = true;
            return new AppSettings();
        }

        var settings = JsonSerializer.Deserialize<AppSettings>(content, JsonOptions);
        // 더 새로운 앱이 저장한 파일을 이 버전의 형식으로 덮어쓰면 새 항목이 사라진다
        return settings?.Version is >= 1 and <= AppSettings.SupportedVersion
            ? settings
            : throw new JsonException($"지원하지 않는 설정 파일입니다(버전 {settings?.Version})");
    }

    /// <summary>쓸 수 없는 파일의 이름을 바꿔 보관하고 새 이름을 돌려준다. 보관하지 못하면 null.</summary>
    private string? TryKeep(string reason)
    {
        var name = $"{FileName}.{reason}-{DateTime.Now:yyyyMMdd-HHmmss-fff}";
        try
        {
            File.Move(_path, Path.Combine(Folder, name));
            return name;
        }
        catch (Exception e) when (IsFileFailure(e))
        {
            return null;
        }
    }

    private static bool IsFileFailure(Exception e) => e is IOException or UnauthorizedAccessException;
}

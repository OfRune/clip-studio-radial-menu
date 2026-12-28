using System.IO;
using System.Text.Json;
using PaletteNudge.Settings;
using PaletteNudge.Slots;
using PaletteNudge.Strings;

namespace PaletteNudge.Presets;

/// <param name="Problem">가져올 수 없는 이유. 읽었으면 빈 문자열.</param>
internal sealed record PresetFileResult(IReadOnlyList<PresetSettings> Presets, string Problem = "");

/// <summary>
/// 세트를 다른 PC로 옮기는 JSON 파일(settings-storage FR-015). 세트의 이름과 슬롯 연결만 쓰고 읽는다.
/// 바로 실행 키와 CSP 경로는 쓰지 않고, 파일에 있어도 읽지 않는다.
/// </summary>
internal static class PresetFile
{
    private const string FormatName = "paletteNudge-sets";
    private const int SupportedVersion = 1;

    /// <summary>세트 파일은 수십 KB다. 잘못 고른 큰 파일을 읽느라 앱이 멈추지 않게 한다.</summary>
    private const long MaxBytes = 4 * 1024 * 1024;

    /// <summary>쓰지 못하면 <see cref="IOException"/>이나 <see cref="UnauthorizedAccessException"/>을 낸다.</summary>
    public static void Write(string path, IReadOnlyList<PresetSettings> presets) =>
        File.WriteAllBytes(path, JsonSerializer.SerializeToUtf8Bytes(
            new Content
            {
                Format = FormatName,
                Version = SupportedVersion,
                Sets = [.. presets.Select(preset => new Set { Name = preset.Name.Trim(), Slots = SlotsOf(preset) })],
            },
            SettingsStore.JsonOptions));

    /// <summary>파일의 세트를 읽는다. 한 곳이라도 형식이 다르면 아무것도 돌려주지 않는다.</summary>
    public static PresetFileResult Read(string path)
    {
        try
        {
            using var stream = File.OpenRead(path);
            var content = stream.Length <= MaxBytes ? JsonSerializer.Deserialize<Content>(stream, SettingsStore.JsonOptions) : null;
            return content switch
            {
                { Format: FormatName, Version: > SupportedVersion } => Fail(Ui.Get("presetFile.newer")),
                { Format: FormatName, Version: SupportedVersion, Sets.Count: > 0 } when content.Sets.All(IsValid) =>
                    new PresetFileResult([.. content.Sets.Select(ToSettings)]),
                _ => Fail(Ui.Get("presetFile.badFormat")),
            };
        }
        catch (JsonException)
        {
            return Fail(Ui.Get("presetFile.badFormat"));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return Fail(Ui.Get("presetFile.readFailed"));
        }
    }

    private static PresetFileResult Fail(string problem) => new([], problem);

    /// <summary>슬롯 8개의 연결. 설정 파일을 직접 고쳐 남은 쓸 수 없는 연결은 비운다.</summary>
    private static List<Slot> SlotsOf(PresetSettings preset) =>
    [
        .. Enumerable.Range(1, SlotListViewModel.SlotCount).Select(number =>
        {
            var link = preset.Slots.FirstOrDefault(slot => slot?.No == number)?.Link;
            return new Slot { No = number, Link = link is not null && SlotListViewModel.IsUsable(link) ? link : null };
        }),
    ];

    private static bool IsValid(Set? set) =>
        set is not null
        && PresetListViewModel.IsValidName(set.Name)
        && set.Slots.All(slot =>
            slot is { No: >= 1 and <= SlotListViewModel.SlotCount } && (slot.Link is null || SlotListViewModel.IsUsable(slot.Link)))
        && set.Slots.DistinctBy(slot => slot!.No).Count() == set.Slots.Count;

    private static PresetSettings ToSettings(Set? set) => new()
    {
        Name = set!.Name.Trim(),
        Slots = [.. set.Slots.Select(slot => new SlotSettings { No = slot!.No, Link = slot.Link })],
    };

    private sealed record Content
    {
        public string Format { get; init; } = "";

        public int Version { get; init; }

        public IReadOnlyList<Set?> Sets { get; init; } = [];
    }

    private sealed record Set
    {
        public string Name { get; init; } = "";

        public IReadOnlyList<Slot?> Slots { get; init; } = [];
    }

    private sealed record Slot
    {
        public int No { get; init; }

        public SlotLinkSettings? Link { get; init; }
    }
}

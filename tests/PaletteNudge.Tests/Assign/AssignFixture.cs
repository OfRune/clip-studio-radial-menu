using System.IO;
using PaletteNudge.Assign;
using PaletteNudge.Csp;
using PaletteNudge.Features;
using PaletteNudge.Logging;
using PaletteNudge.Presets;
using PaletteNudge.Settings;
using PaletteNudge.Slots;
using PaletteNudge.Tests.Tools;
using PaletteNudge.Tools;

namespace PaletteNudge.Tests.Assign;

/// <summary>시험용 도구 파일과 기능 목록으로 만든 슬롯 할당 화면.</summary>
internal sealed class AssignFixture : IDisposable
{
    private static readonly FeatureDb Db = FeatureDb.FromText(
        "id,kind,stage,name,description,command,defaultKeys,steps\n"
        + "F1,shortcut,파일,저장,작업을 기록한다,filesave,,\n"
        + "F2,shortcut,파일,열기,,fileopen,,\n"
        + "M1,macro,편집,저장 두 번,,,,F1;F1\n");

    private static readonly FeatureKeys Keys = new([new MenuShortcut("filesave", "S", 4)], _ => null);

    private readonly string _root = Directory.CreateTempSubdirectory("paletteNudge-test-").FullName;
    private readonly ToolCatalog _catalog = new(NullLog.Instance);

    public AssignFixture()
    {
        FakeToolFile.CreatePens(Prepare(CspSettingsFolder.ToolFilePathIn(_root)));
        FakeToolFile.CreateMenu(Prepare(CspSettingsFolder.MenuShortcutPathIn(_root)), ("0", 0));
        FakeToolFile.AddStepCommands(CspSettingsFolder.MenuShortcutPathIn(_root));
        Slots = new SlotListViewModel(new SlotSettings?[SlotListViewModel.SlotCount], NullLog.Instance);
        Slots.UseFeatures(Db, Keys);
        var tools = new ToolListViewModel(_catalog);
        Items = new ItemListViewModel(Slots, tools, new FeatureListViewModel(Db, Keys));
        Assign = new SlotAssignViewModel(Slots, Items, new PresetListViewModel([new PresetSettings { Name = "세트 1" }], Slots, _ => true));
        Presets = Assign.Presets;
    }

    public SlotListViewModel Slots { get; }

    public ItemListViewModel Items { get; }

    public SlotAssignViewModel Assign { get; }

    public PresetListViewModel Presets { get; }

    public IEnumerable<string> Names => Slots.Slots.Select(slot => slot.ListName);

    public void Dispose() => Directory.Delete(_root, recursive: true);

    public void ReadTools()
    {
        // 화면 시험의 STA 스레드에서 기다려도 멈추지 않게 다른 스레드에서 읽는다
        Task.Run(() => _catalog.UseFolderAsync(_root)).GetAwaiter().GetResult();
        Slots.UseTools(new KeySequenceBuilder(_catalog.Result, _catalog.MenuKeys));
    }

    /// <summary>CSP에서 "마커" 그룹의 사인펜 뒤에 서브툴을 가져온 것처럼 파일을 바꾸고 다시 읽는다.</summary>
    public void Import(byte id, string name)
    {
        var path = CspSettingsFolder.ToolFilePathIn(_root);
        FakeToolFile.AddNode(path, id, name);
        FakeToolFile.Execute(path, $"UPDATE Node SET NodeNextUuid = {FakeToolFile.Uuid(id)} WHERE NodeName = '사인펜'");
        Task.Run(_catalog.ReloadAsync).GetAwaiter().GetResult();
        Slots.UseTools(new KeySequenceBuilder(_catalog.Result, _catalog.MenuKeys));
    }

    public ItemRow Row(string name) => Items.Rows.First(row => row.Name == name && (row.Tool?.SubToolUuid is not null || row.Feature is not null || row.IsHeader));

    private static string Prepare(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        return path;
    }
}

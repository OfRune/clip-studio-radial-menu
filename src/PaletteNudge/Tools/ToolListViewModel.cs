using System.ComponentModel;

namespace PaletteNudge.Tools;

/// <summary>도구 영역에 보이는 목록과 읽기 상태.</summary>
internal sealed class ToolListViewModel : INotifyPropertyChanged
{
    private readonly ToolCatalog _catalog;

    public ToolListViewModel(ToolCatalog catalog)
    {
        _catalog = catalog;
        // 이름이 비어 있으면 모든 속성이 바뀐 것으로 본다
        catalog.Changed += (_, _) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public IReadOnlyList<Tool> Tools => _catalog.Tools;

    public bool CanReload => !_catalog.IsReading;

    public string ErrorText => _catalog switch
    {
        { HasFailed: false } => "",
        { Tools.Count: 0 } => "CSP의 도구 정보를 읽지 못했습니다",
        _ => "CSP의 도구 정보를 읽지 못했습니다. 앞서 읽은 목록을 보여 줍니다",
    };

    public string LastReadText => _catalog.LastReadAt is { } time ? $"마지막으로 읽은 시각: {time:yyyy-MM-dd HH:mm:ss}" : "아직 읽지 않았습니다";
}

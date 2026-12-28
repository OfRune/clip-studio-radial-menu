namespace PaletteNudge.Tests;

/// <summary>
/// XAML 화면을 만드는 테스트. WPF는 화면 자원을 프로세스 하나에 하나만 두고 함께 쓰는데 여러 스레드가 동시에 읽으면 깨지므로 겹쳐 돌리지 않는다.
/// </summary>
[CollectionDefinition(Name)]
public sealed class WpfCollection
{
    public const string Name = "WPF";
}

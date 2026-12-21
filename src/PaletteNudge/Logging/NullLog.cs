namespace PaletteNudge.Logging;

/// <summary>아무것도 남기지 않는 로그. 로그 기능을 뺄 때 <see cref="App"/>에서 <see cref="LogService"/> 대신 고른다(design 3.1절).</summary>
internal sealed class NullLog : ILog
{
    public static readonly NullLog Instance = new();

    private NullLog()
    {
    }

    /// <inheritdoc />
    public void Write(string kind, object data)
    {
    }

    /// <inheritdoc />
    public void WriteError(string call, Exception error)
    {
    }
}

namespace PaletteNudge.Logging;

/// <summary>
/// 동작 로그를 남기는 곳(FR-049). 로그를 쓰는 부품은 이것만 받고, 어느 구현을 쓸지는 <see cref="App"/>가 시작할 때 한 곳에서 정한다.
/// 로그를 빼도 다른 기능이 그대로 동작하도록, 부르는 쪽은 결과를 기다리거나 읽지 않는다.
/// </summary>
internal interface ILog
{
    /// <summary>한 줄을 남긴다. 쓰기를 기다리지 않는다.</summary>
    /// <param name="kind">일의 종류(relay, skip, csp, error 등).</param>
    /// <param name="data">관련 값. 넘긴 뒤에는 바꾸지 않아야 한다.</param>
    void Write(string kind, object data);

    /// <summary>실패한 호출의 이름과 오류 코드를 남긴다. 오류 문구에는 파일 이름 같은 값이 섞일 수 있어 넣지 않는다.</summary>
    void WriteError(string call, Exception error);
}

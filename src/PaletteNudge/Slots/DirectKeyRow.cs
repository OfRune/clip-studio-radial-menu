using PaletteNudge.Strings;

namespace PaletteNudge.Slots;

/// <summary>바로 실행 키 한 줄(FR-001). 키 하나와 연결 하나를 묶고, 세트와 상관없이 언제나 같은 일을 한다.</summary>
internal sealed class DirectKeyRow : SlotRow
{
    /// <param name="number">줄 번호(1~8).</param>
    /// <param name="virtualKey">저장된 키. 없으면 null.</param>
    /// <param name="link">저장된 연결. 없으면 null.</param>
    /// <param name="findProblem">쓸 수 없는 키면 이유를, 쓸 수 있으면 null을 돌려준다.</param>
    public DirectKeyRow(int number, int? virtualKey, SlotLink? link, Func<KeyInput, int, string?> findProblem)
        : base(number, link)
    {
        Key = new Input(this, virtualKey, findProblem);
        Key.PropertyChanged += (_, _) => NotifyAll();
    }

    public KeyInput Key { get; }

    public override string Title => Ui.Format("directKey.title", Number);

    /// <summary>키와 연결이 모두 있는지. 하나라도 없으면 저장하지 않고 그 키를 받지도 않는다.</summary>
    public bool IsReady => Key.VirtualKey is not null && Link is not null;

    public override string ProblemText => Key.ProblemText;

    public override string NoticeText => string.Join(". ", new[] { MissingText, Key.NoticeText }.Where(text => text != ""));

    public override string FullText => string.Join(", ", new[] { Title, Key.KeyText, ListName, ProblemText, LinkProblemText }.Where(text => text != ""));

    /// <summary>키와 연결 중 하나만 있으면 남은 것을 정하라는 안내.</summary>
    private string MissingText =>
        IsReady || (Key.VirtualKey is null && Link is null) ? ""
        : Link is null ? Ui.Get("directKey.needsLink")
        : Ui.Get("directKey.needsKey");

    private sealed class Input(DirectKeyRow row, int? virtualKey, Func<KeyInput, int, string?> findProblem) : KeyInput(virtualKey)
    {
        public override string Title => row.Title;

        public override string KeyInputName => Ui.Format("directKey.keyInputName", row.Title, KeyName);

        public override string ClearName => Ui.Format("directKey.clearName", row.Title);

        protected override string? FindProblem(int virtualKey) => findProblem(this, virtualKey);
    }
}

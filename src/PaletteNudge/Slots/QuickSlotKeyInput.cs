using PaletteNudge.Strings;

namespace PaletteNudge.Slots;

/// <summary>원형 퀵슬롯을 부르는 키의 입력(ui-ux FR-036). 기본값은 없고, 비어 있으면 원형 퀵슬롯이 꺼진다.</summary>
/// <param name="findProblem">쓸 수 없는 키면 이유를, 쓸 수 있으면 null을 돌려준다.</param>
internal sealed class QuickSlotKeyInput(int? virtualKey, Func<KeyInput, int, string?> findProblem) : KeyInput(virtualKey)
{
    public override string Title => Ui.Get("slots.quickSlotKey");

    public override string KeyInputName => Ui.Format("slots.quickSlotKeyInputName", KeyName);

    public override string ClearName => Ui.Get("slots.quickSlotClearName");

    protected override string? FindProblem(int virtualKey) => findProblem(this, virtualKey);
}

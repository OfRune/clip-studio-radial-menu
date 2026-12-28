using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using PaletteNudge.Slots;

namespace PaletteNudge.Views;

/// <summary>키 하나를 눌러서 지정하고 지우는 칸(ui-ux FR-041). 화면에 묶인 <see cref="KeyInput"/>을 다룬다.</summary>
public partial class KeyInputBox : UserControl
{
    public KeyInputBox()
    {
        InitializeComponent();
        // 다른 세트나 칸으로 바뀌면 앞 칸이 키를 기다린 채로 남지 않게 한다
        DataContextChanged += (_, e) => (e.OldValue as KeyInput)?.CancelCapture();
    }

    private KeyInput? Input => DataContext as KeyInput;

    private void OnKeyClick(object sender, RoutedEventArgs e) => Input?.StartCapture();

    private void OnClearClick(object sender, RoutedEventArgs e) => Input?.Clear();

    private void OnLostFocus(object sender, KeyboardFocusChangedEventArgs e) => Input?.CancelCapture();

    /// <summary>키를 받는 동안에는 Enter, Alt, F10처럼 창이 쓰는 키도 키 입력으로 다룬다.</summary>
    private void OnKeyDown(object sender, KeyEventArgs e)
    {
        var key = e.Key switch
        {
            Key.System => e.SystemKey,
            Key.ImeProcessed => e.ImeProcessedKey,
            Key.DeadCharProcessed => e.DeadCharProcessedKey,
            _ => e.Key,
        };
        e.Handled = Input?.HandleKey(key, Keyboard.Modifiers != ModifierKeys.None, e.IsRepeat) == true;
    }
}

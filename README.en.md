# PaletteNudge - Radial Menu for Clip Studio Paint

[한국어](README.md) | English

A radial menu for Clip Studio Paint on Windows. Press a key and it opens at your cursor, so you don't have to go back to the palettes to switch brushes.

<p align="center">
  <img src="assets/ring-draw.png" width="360" alt="The drawing set, opened with F1">
  <img src="assets/ring-edit.png" width="360" alt="The editing set, opened with F2">
</p>

[**Download**](https://github.com/OfRune/clip-studio-radial-menu/releases/latest) (Windows 10 or later, 64-bit, Clip Studio Paint 1.x–5.x)

The app is in Korean only for now. It's unfinished and still changing, so if something looks wrong, please [open an issue](https://github.com/OfRune/clip-studio-radial-menu/issues). English is fine.

## Install

1. Download the zip, extract everything and run `PaletteNudge.exe`. It isn't code-signed, so if Windows shows "Windows protected your PC", click "More info" → "Run anyway".
2. Follow the setup window (첫 설정 도움). It adds a few shortcuts to Clip Studio Paint, so you'll have to close CSP once along the way.
3. Start CSP again and press <kbd>F1</kbd> on the canvas.

If you've only just installed CSP, open and close it once first. Its settings files don't exist until then.

## Usage

<kbd>F1</kbd> opens the drawing set and <kbd>F2</kbd> the editing set. Hold the key, move toward a slice and let go to run it. If you tap the key instead, the menu stays open and you can click a slice. The middle is a color picker.

You can change the slices and the keys in the settings window, and make up to 20 sets.

![Settings window](assets/settings.png)

For something you use all the time, set a direct key (바로 실행 키). It runs without opening the menu.

To open the menu with a pen button, assign a set key such as <kbd>F1</kbd> to the button in your tablet driver. I've mostly tested with a mouse, so let me know if something doesn't work with your tablet.

## Before you use it

- CSP's own F1 (Help) and F2 (Cut) don't work while the app is running. Change the set keys if you need them. The same goes for any key you use as a direct key.
- Closing the window leaves the app in the tray. To quit, right-click the tray icon and choose "종료".
- Commands are run by pressing their shortcuts for you, so a command with no shortcut needs one in CSP before you can pick it.
- Deleting the app doesn't remove the shortcuts it added to CSP. [Undo the changes](#undoing-the-changes) first.

## What it changes

In Clip Studio Paint, it changes **shortcuts only**. Your brushes and brush settings aren't touched.

- **Sub tool shortcuts:** in 10 common groups such as pen, pencil and eraser, one sub tool gets a key from F13–F24 (or F9–F12 if those run out). The app presses that key to get to the group. If the group already has a usable shortcut, the app uses that instead. If an existing shortcut has to be replaced, the list shows which one.
- **Screen color picking (화면색 추출):** used by the color picker in the middle of the menu. If it has no shortcut, the app sets Ctrl+Alt+Shift+F24, or one of F13–F23 with the same modifiers if that is taken.

If you put a sub tool from another group in a slice, that group may need a shortcut too. The app asks you first in the same way.

<img src="assets/setup.png" width="480" alt="The setup window listing the shortcuts to be changed">

You see the list first, and nothing changes until you click "이대로 지정" (apply). The files are backed up to `%APPDATA%\paletteNudge\backups` right before the change.

The app's own settings and logs stay in `%APPDATA%\paletteNudge` on your PC.

## Undoing the changes

1. In the settings window, open "정보" (Info) and click **CSP 단축키를 처음 상태로 복원** (restore CSP shortcuts).

   <img src="assets/info.png" width="640" alt="The restore option on the info page">

2. Check the list of shortcuts and click "이대로 복원" (restore).

   <img src="assets/restore.png" width="480" alt="The list of shortcuts to be restored">

3. If CSP is open, save your work and close it. The shortcuts are restored once it closes.

This puts your shortcuts back to what they were when you first ran the app. **Tool and sub tool shortcuts you changed yourself after that are reverted too**, so check the list in step 2. To use the app again afterwards, run the setup (첫 설정 도움) from "CSP 연결".

To reset only the app's own settings, such as sets and keys, use "앱 설정 초기화" just below it. CSP shortcuts stay as they are.

## Build

You need the .NET 10 SDK.

```bash
dotnet run --project src/PaletteNudge
```

## License

[MIT](LICENSE). Bundled libraries are listed in [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt).

This is a personal project and isn't affiliated with CELSYS.

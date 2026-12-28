# PaletteNudge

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

## Good to know

- CSP's own F1 (Help) and F2 (Cut) don't work while the app is running. Change the set keys if you need them.
- The app edits CSP's shortcut settings. It shows you the changes first and backs the files up to `%APPDATA%\paletteNudge\backups`. To undo them, use "CSP 단축키를 처음 상태로 복원" on the info page (정보).
- Commands are run by pressing their shortcuts for you, so a command with no shortcut needs one in CSP before you can pick it.
- Closing the window leaves the app in the tray. To quit, right-click the tray icon and choose "종료".
- Settings and logs stay in `%APPDATA%\paletteNudge` on your PC.

## Build

You need the .NET 10 SDK.

```bash
dotnet run --project src/PaletteNudge
```

## License

[MIT](LICENSE). Bundled libraries are listed in [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt).

This is a personal project and isn't affiliated with CELSYS.

# PaletteNudge

[한국어](README.md) | **English**

**A radial menu and hotkey tool for Clip Studio Paint (CSP) on Windows.**
Switch brushes and sub tools, run CSP commands, and pick colors right at your cursor, without traveling to the palettes. Free and open source.

[**Download the latest version**](https://github.com/OfRune/clip-studio-radial-menu/releases/latest) · Windows 10 or later, 64-bit · Clip Studio Paint 1.x

> **The app's interface is currently in Korean only.** It has been tested only with Clip Studio Paint 1.x.

<!-- Image 1: assets/radial-menu.gif — opening the radial menu on the canvas, switching brushes and drawing a line -->

## Features

### Radial menu
Press your quick slot key to open a ring of eight slices at the cursor.
- **Hold:** move toward a slice and release the key to run it.
- **Tap:** the ring stays open so you can click a slice with a mouse or pen.
- **Color circle in the center:** choose your drawing color without closing the ring.

<!-- Image 2: assets/color-picker.gif — picking a color in the center of the ring -->

### Eight slots
Assign sub tools, tool groups, or CSP commands to slots and run them with F1–F8. You can change the keys. Sub tools are picked from a list read from your own copy of CSP.

### Sets
Keep a separate slot layout for each stage of your work, such as sketching, line art and coloring, or finishing. Scroll the mouse wheel over the ring to switch sets. You can create up to 20 sets and share them as files.

<!-- Image 3: assets/slots.png — the slot screen -->

### Appearance
Adjust the size of the ring and choose a gray or dark gray theme. An optional overlay keeps your eight slots visible on top of CSP.

## Installation

1. Download `PaletteNudge-<version>-win-x64.zip` from the [latest release](https://github.com/OfRune/clip-studio-radial-menu/releases/latest) and **extract all files**. You don't need to install .NET.
2. Run `PaletteNudge.exe`. If a "Windows protected your PC" window appears, select "More info", then "Run anyway". It appears because the app isn't code-signed yet.
3. Follow the first-time setup (첫 설정 도움) to assign the shortcuts the app needs in CSP. It shows you every change first, and applies them only after you confirm and close CSP.
4. On the slot screen (슬롯), set a **quick slot key** (퀵슬롯 키) and fill the slots with the sub tools or commands you want.

Run CSP at least once after installing it so that the app can find it.

## FAQ

### Can I use a radial menu (pie menu) in Clip Studio Paint?
Yes. Keep PaletteNudge running and press the key you chose to open a radial menu at the cursor. It opens only while CSP is the active window.

### Does it work with Clip Studio Paint 2.x or later?
Only 1.x is supported for now. On 2.x and later, assigning and restoring CSP shortcuts automatically is blocked, and the other features haven't been tested. Support for 2.x and later is planned next.

### Does it change my CSP settings?
It writes a few shortcuts to CSP's shortcut settings files: base keys used to reach sub tools (such as F13–F24) and a shortcut for picking a color from the screen. It asks you first and backs up the files to `%APPDATA%\paletteNudge\backups`. You can undo the changes with "CSP 단축키를 처음 상태로 복원" (restore CSP shortcuts) on the info screen.

### Does it work with a pen tablet?
It's designed to open from a pen button: assign the quick slot key to the button in your tablet driver. However, testing so far has mostly been done with a mouse. If you run into a problem with your tablet, please [open an issue](https://github.com/OfRune/clip-studio-radial-menu/issues).

### What happens to F1–F8 in CSP?
While the app is running and CSP is the active window, the app receives your slot keys, so CSP shortcuts on the same keys won't work. You can change or clear them.

### Why can't I select some commands?
The app runs commands by pressing their CSP shortcuts for you. If a command has no shortcut, assign one in CSP's shortcut settings first.

### How do I quit the app?
Closing the window leaves it running in the notification area. Right-click its icon and select "종료" (Quit).

### Where is my data stored?
Settings are saved in `%APPDATA%\paletteNudge`, and activity logs in its `logs` folder. Both stay on your PC.

## Feedback

Please [open an issue](https://github.com/OfRune/clip-studio-radial-menu/issues) with your CSP version, the app version (shown on the info screen), and what you were doing. English is welcome.

## Build from source

Requires the .NET 10 SDK. Built with C# and WPF.

```bash
dotnet run --project src/PaletteNudge
dotnet publish src/PaletteNudge -p:PublishProfile=release -o publish
```

## License

[MIT](LICENSE). Licenses for bundled software are listed in [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt).

Clip Studio Paint is a product of CELSYS. PaletteNudge is an independent project and is not affiliated with CELSYS.

# Console Snip

A tiny Windows helper for people who work with AI coding agents in the terminal (Claude Code,
Codex CLI, Gemini CLI, aider …).

A small ✂ button docks to the right edge of your Windows Terminal window. Click it, drag a
rectangle anywhere on any monitor, and:

1. the region is saved as a PNG in your **Downloads** folder
   (`snip_2026-11-27_22-41-05.png`, no file-name prompt), and
2. the **full path of the image is copied to the clipboard**, and focus goes back to the terminal.

Press **Ctrl+V** in the console and the path is pasted. Claude Code turns a pasted image path
into an image attachment, so "show the agent what I see" becomes two clicks and a paste.

## Features

- Follows the active terminal window (Windows Terminal, classic console, mintty/Git Bash) and
  hides when another app is in front.
- Sits just outside the right edge of the window, or just inside it when the window is
  maximized.
- Works across multiple monitors, including portrait monitors and negative coordinates. The process is\n  per-monitor DPI aware. It captures at full physical resolution and saves lossless PNG.
- **Esc** or right-click cancels a snip.
- Right-click the button for **Open Downloads** and **Quit Snip**.
- Single file, about 400 lines of C#. No installer, no dependencies, no network access, no
  telemetry.

## Build and install

Snip is built with the C# compiler that ships with Windows (.NET Framework 4.x), so there is
nothing to install.

```powershell
git clone https://github.com/Birdybow/console-snip.git
cd console-snip
.\build.ps1 -Startup -Run
```

| Switch     | What it does                                                          |
|------------|-----------------------------------------------------------------------|
| (none)     | Builds `Snip.exe` next to the script                                  |
| `-Startup` | Adds a shortcut to your Startup folder, so Snip runs when you log in  |
| `-Run`     | Starts Snip right away                                                |

If PowerShell blocks the script, run
`powershell -ExecutionPolicy Bypass -File .\build.ps1 -Startup -Run`.

A prebuilt `Snip.exe` is attached to each
[release](https://github.com/Birdybow/console-snip/releases). It is not code-signed, so Windows
SmartScreen may warn the first time you run it. Building from source avoids that.

## Uninstall

Right-click the button and choose **Quit Snip**. Then delete `Snip.lnk` from your Startup
folder (`Win+R` → `shell:startup`) and delete the folder.

## How it works

- A 150 ms timer checks the foreground window. If its class is a terminal
  (`CASCADIA_HOSTING_WINDOW_CLASS`, `ConsoleWindowClass` or `mintty`), the button docks to the
  window's visible frame, read with `DwmGetWindowAttribute`.
- The button window is `WS_EX_NOACTIVATE`, so clicking it never steals focus from the terminal.
- On click, Snip freezes the whole virtual desktop into a bitmap and shows it dimmed in a
  borderless overlay. The selected rectangle is cropped from the frozen bitmap, so the image
  contains exactly the pixels that were on screen.
- The process is per-monitor DPI aware (v2), so all coordinates are physical pixels.
- The Downloads folder is resolved with `SHGetKnownFolderPath`, so a relocated Downloads folder
  works too.

## Requirements

Windows 10 or 11.

## License

MIT, see [LICENSE](LICENSE).

<p align="center">
  <img src="docs/logo.png" alt="Bindora logo" width="160">
</p>

<h1 align="center">Bindora</h1>

<p align="center"><b>An advanced macro maker for Windows, made by Ryliaya.</b><br>
Free, no ads, no account needed.</p>

<p align="center">
  <a href="https://github.com/Ryliaya/Bindora/releases/latest"><b>⬇ Download the latest version</b></a>
</p>

---

## What it does

Bindora records what you do with your mouse and keyboard and plays it back, as many times as you like. It goes much further than simple recorders like TinyTask: every step can be edited, and macros can react to what is on your screen.

## Features

**Record and play**
- Record mouse movement, clicks, scrolling and keys, with the original timing
- Play at any speed, repeat a set number of times or forever, or start at a time of day
- Global hotkeys (F8 record, F9 play / stop, F10 stop everything) that work in any program, and can be changed to any key with Ctrl, Alt and / or Shift

**Edit everything**
- A step list you can edit, reorder, copy, paste, enable / disable, undo and redo
- Add steps by hand: clicks, double-clicks, press / hold / release, moves, scrolling, key presses, holding keys, repeating keys (a set number of times or forever), typing text, waits
- Labels, go to, repeat blocks and stop steps
- **Run at the same time**: a block of steps runs on its own track, for example spamming keys while the rest of the macro walks around

**React to the screen**
- **Find image**: look for a picture on screen and click it, move to it, press a key or jump to a label, with a different choice for when it is not found
- **Check pixel color** at one spot or anywhere in an area
- **Chase nearest enemy**: finds the nearest target on screen and walks toward it with movement keys, by turning the camera, or by clicking on it
- **Wait for window** with a given title

**Share and run**
- **Export as program**: turn a macro into a stand-alone .exe that plays with its own hotkeys, no install needed
- **Compact mode**: shrink Bindora down to a small hotkey player
- Opens TinyTask (.rec) and Macro Recorder (.mcr) files
- Light and dark mode
- Game mode and Roblox-friendly input for games

## Install

1. Download **Bindora-Setup-1.7.exe** from the [Releases page](https://github.com/Ryliaya/Bindora/releases/latest).
2. Run it. If Windows SmartScreen warns about an unknown publisher, click **More info → Run anyway**.
3. Open Bindora from the Start menu or the desktop shortcut.

Bindora runs on Windows 10 and 11. The installer does not need administrator rights.

## Quick start

1. Press **Record (F8)** and do what you want repeated.
2. Press **F8** again to stop. Your actions appear as a list of steps.
3. Press **Play (F9)** to replay them. **F10** stops everything.

Press **F1** in Bindora for the full user guide.

## Building from source

Bindora is written in C# and builds with the compiler that is already part of Windows, so nothing extra is needed for the program itself.

- `ci.bat` builds `Bindora.exe`.
- `Make-Installer.bat` builds the program and then the installer, which needs [Inno Setup](https://jrsoftware.org/isinfo.php) (free).

The source code is in the `src` folder.

## Credits

Made by **Ryliaya**.

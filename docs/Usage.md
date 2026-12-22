# Using Meldii & Addon Info

## Adding, enabling, and removing addons

1. Get the addon as a `.zip` that contains a `melder_info.ini` file. These are the same zips Melder and older Meldii used.
2. Drag the zip onto the Meldii window, or copy it into `%LOCALAPPDATA%\Melder\addons`.
3. Tick the addon in the list to install it. Untick it to remove it.

The library folder watcher picks up zips you copy in, so they show up in the list.

Enabling an addon installs it under `Documents\Firefall\Addons`. Enabling a mod copies it into the game folder and keeps a backup of the files it replaces. Untick either one to remove it.

Right-click an addon to delete the zip from the library, or to open the folder it was installed to.

If Firefall is in a protected folder such as Program Files, Meldii asks to restart as administrator so it can copy mods into the game folder. Managing the library does not need administrator rights.

## Creating and editing melder_info.ini

If the zip has no `melder_info.ini`, Meldii asks whether to create one. The same form is under **Create Addon Info**. Fill in at least the title and destination, then save. A drop writes the ini into a copy in the library and does not change the original zip. Right-click an addon already in the list to edit its info.

Destination presets are grouped as:

- **Addons Folder (%USERPROFILE%\Documents\Firefall\Addons)** for a normal addon. The file still stores `gui/components/MainUI/Addons`.
- `gui`, `gui/lib`, `gui/skins`, and `gui/components/MainUI`
- `HUD/*` and `Panels/*` for core UI edits
- **Custom...** for any other path under the Firefall `system` folder

The live **Installs to:** preview shows the exact target folder as you pick or type, and flags blocked paths (`\bin\`, `\gui\UISets\`, `\gui\components\LoginUI\`).

![Manifest Editor Destination dropdown](../Media/manifest-destinations.png)

New info files use `TITLE`, `AUTHOR`, `VERSION`, `PATCH`, `URL`, `DESTINATION`, and `DESCRIPTION`. Older files that say `COMPATIBLE`, `DEST`, or `DESC` still load, and editing one keeps those names plus any extra lines such as `PROVIDERTYPE=git` or `UPDATEURL`. `PROVIDERTYPE` is ignored. `UPDATEURL` is only used for the optional GitHub addon update check. A zip with no info guesses the title from its single top folder (or the zip name) and `gui/components/MainUI/Addons`, or `gui/lib` when the files are named `lib_*.lua`.

## Finding and launching Firefall

Meldii looks for the Firefall folder in the registry, in Desktop and Start Menu shortcuts, or in an ARES folder such as `C:\ARES35-Test`. You can also set the folder yourself in Settings.

Launch starts `ARES35-Launcher.ps1` in the game folder with hidden PowerShell when that file is there. Otherwise it tries `ARES-35 Launcher.cmd`, then `Play.cmd`, then Steam (`steam://run/227700`). Settings has a launch command and an arguments box if you want to paste your own line.

[Back to README](../README.md)

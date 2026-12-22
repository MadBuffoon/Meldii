# Meldii

Meldii is an offline-capable addon manager for Firefall. It is a .NET 8 revival of the MIT-licensed Meldii app originally by Arkii (forked from GoomiiV2/Meldii). GitHub update checks are on by default; turn them off in Settings to stay fully offline. Nothing downloads unless you ask.

![Meldii](Media/ss1.png)

## Download

Get the latest build from [Releases](https://github.com/MadBuffoon/Meldii/releases). `Meldii.exe` needs the .NET 8 Desktop Runtime. `Meldii-selfcontained.exe` is a standalone copy and does not need a separate runtime install.

## What's New in v2.0.6

- Clearer Manifest Editor destinations: replaced the confusing `gui/components/MainUI/Addons` dropdown label with **Addons Folder (`%USERPROFILE%\Documents\Firefall\Addons`)** (still saves `gui/components/MainUI/Addons` in `melder_info.ini` for Melder compatibility).
- Organized Core UI presets grouped by folder (`gui`, `gui/lib`, `gui/skins`, `MainUI`, `HUD`, and `Panels`), plus a **Custom...** option for any other path.
- Live **"Installs to:"** preview showing the exact target folder as you pick or type, with warnings for blocked paths.

![Manifest Editor Destination dropdown](Media/manifest-destinations.png)

See the [v2.0.6 release](https://github.com/MadBuffoon/Meldii/releases/tag/v2.0.6).

## Quick Start

1. Get the addon as a `.zip` that contains a `melder_info.ini` file. These are the same zips Melder and older Meldii used.
2. Drag the zip onto the Meldii window, or copy it into `%LOCALAPPDATA%\Melder\addons`.
3. Tick the addon in the list to install it. Untick it to remove it.

## Guides

- [Using Meldii & Addon Info](docs/Usage.md) — add, enable, and remove addons and mods, edit `melder_info.ini`, and launch Firefall or ARES-35.
- [GitHub Updates (Meldii & Addons)](docs/GitHub-Updates.md) — how update checks work, how to update Meldii and addons, and how addon authors publish a release.
- [What Changed from Original Meldii](docs/What-Changed.md) — what the older online features were, what was removed, and what still works on your PC.
- [Building from Source](docs/Building.md) — build and publish a single `Meldii.exe` with the .NET 8 SDK.

## License

MIT. Copyright (c) 2015 Arkii. The copyright notice in [LICENSE](LICENSE) is unchanged.

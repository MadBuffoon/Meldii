# Meldii

Offline addon manager for Firefall. This is a revival of the MIT-licensed Meldii app (originally by Arkii, forked from GoomiiV2/Meldii). It runs on .NET 8. GitHub update checks are on by default. Turn them off in Settings to stay fully offline. Nothing is downloaded unless you ask.

![Meldii](Media/ss1.png)

Copyright (c) 2015 Arkii. See [LICENSE](LICENSE).

## What changed

Older Meldii downloaded addons, logged into the Firefall forums, checked GitHub for a new Meldii.exe, and asked the Firefall patch server if the game was out of date. Those sites are gone. This build does not call them.

Removed:

- The built-in updater (`Meldii.Updater`, `--update`, and the version check)
- The Firefall patch check (`operator.firefall.com` and the "check for patches" setting)
- Forum, direct-download, and Git addon providers
- The "Check For Updates" button and the per-addon download icon
- One-click `melder://` installs and the registry keys they wrote
- Links that opened the old forum and addon pages
- The Help panel's forum BBCode generator
- The prompt that offered to download .NET 4.5

Still works, all on your PC:

- The addon library at `%LOCALAPPDATA%\Melder\addons`
- Dragging a `.zip` onto the window
- The library folder watcher (zips you copy in show up in the list)
- Enabling and disabling addons (installed under `Documents\Firefall\Addons`)
- Enabling and disabling mods (copied into the game folder, with a backup of the files they replace)
- Finding the Firefall folder (registry, Desktop and Start Menu shortcuts, or an ARES folder such as `C:\ARES35-Test`), or setting it yourself in Settings
- Launching the game. If `ARES35-Launcher.ps1` is in the game folder, Launch starts it with hidden PowerShell. Otherwise it tries `ARES-35 Launcher.cmd`, then `Play.cmd`, then Steam (`steam://run/227700`). Settings has a launch command and an arguments box if you want to paste your own line.

Startup does not crash when Firefall is not installed, or when an old settings file or forum cookie is still on disk. The cookie is ignored.

## Add an addon

1. Get the addon as a `.zip` that contains a `melder_info.ini` file. These are the same zips Melder and older Meldii used.
2. Drag the zip onto the Meldii window, or copy it into `%LOCALAPPDATA%\Melder\addons`.
3. Tick the addon in the list to install it. Untick it to remove it.

If the zip has no `melder_info.ini`, Meldii asks whether to create one. The same form is under **Create Addon Info**. Fill in at least the title and destination, then save. A drop writes the ini into a copy in the library and does not change the original zip. Right-click an addon already in the list to edit its info.

New info files use `TITLE`, `AUTHOR`, `VERSION`, `PATCH`, `URL`, `DESTINATION`, and `DESCRIPTION`. Older files that say `COMPATIBLE`, `DEST`, or `DESC` still load, and editing one keeps those names plus any extra lines such as `PROVIDERTYPE=git` or `UPDATEURL`. `PROVIDERTYPE` is ignored. `UPDATEURL` is only used for the optional GitHub addon update check below. A zip with no info guesses the title from its single top folder (or the zip name) and `gui/components/MainUI/Addons`, or `gui/lib` when the files are named `lib_*.lua`.

Right-click an addon to delete the zip from the library, or to open the folder it was installed to.

If Firefall is in a protected folder such as Program Files, Meldii asks to restart as administrator so it can copy mods into the game folder. Managing the library does not need administrator rights.

## Getting addon updates from GitHub (optional)

GitHub update checks for Meldii and addons are on by default. Turn off **Check GitHub for updates** in Settings to keep Meldii fully offline. While that box is off, Meldii does not contact GitHub. Nothing is downloaded unless you ask.

The same switch also checks for a newer Meldii. When **Check GitHub for updates** is on, Meldii checks for a new Meldii release at startup. If there is one, it asks **Update**, **Not now**, or **View release notes**. It downloads nothing unless you click Update. After you choose Update, Meldii downloads the new copy, replaces the exe, and offers to restart. Not now leaves a note in the window for this session.

![Meldii update prompt](Media/update-prompt.png)

In `melder_info.ini`, set `URL` (or `UPDATEURL`) to `https://github.com/<owner>/<repo>`.

Publish a GitHub release whose tag matches `VERSION`. A leading `v` is fine, such as `v1.1` or `1.1`. Don't mark it as a pre-release. Attach one `.zip` with `melder_info.ini` at the zip root.

Users can then update one addon, or use **Update All**. Update All opens a review window, with a link to each release page, and downloads only what they confirm.

![Addon update available](Media/addon-update-available.png)

*Check for updates shows the newer version on the addon's row, with an Update to button.*

![Review Updates window](Media/review-updates.png)

*Update All opens Review Updates, where you choose which addons to update.*

Working example: [InfoBucket](https://github.com/MadBuffoon/InfoBucket) ([releases](https://github.com/MadBuffoon/InfoBucket/releases)). Its info file is:

```
TITLE=Infobucket
AUTHOR=MadBuffoon
VERSION=1.1
PATCH=
URL=https://github.com/MadBuffoon/InfoBucket
DESTINATION=gui/components/MainUI/Addons
DESCRIPTION=Shows your health, ammo, energy and shield info, plus your target info. Movable, scalable, with options.
```

![Addon Info form showing Page address](Media/addon-info-url.png)

*In Create Addon Info, put your GitHub repo link in Page address so Meldii can check it for updates.*

## Build

You need the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) to build. A normal build also needs the **.NET 8 Desktop Runtime** to run.

```
dotnet build -c Release
```

Both publish commands write exactly one file, `Meldii.exe`. No `.pdb` is written next to it.

Framework-dependent (smaller exe, not trimmed, still needs the .NET 8 Desktop Runtime):

```
dotnet publish -c Release -p:PublishProfile=SingleFile
```

The exe is written to `publish\`.

Self-contained (larger exe, not trimmed, no separate runtime install). The WPF native libraries are inside the exe:

```
dotnet publish -c Release -p:PublishProfile=SingleFileSelfContained
```

The exe is written to `publish-selfcontained\`.

## License

MIT. Copyright (c) 2015 Arkii. The copyright notice in [LICENSE](LICENSE) is unchanged.

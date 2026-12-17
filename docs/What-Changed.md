# What Changed from Original Meldii

Older Meldii downloaded addons, logged into the Firefall forums, checked GitHub for a new Meldii.exe, and asked the Firefall patch server if the game was out of date. Those sites are gone. This build does not call them.

The old `Meldii.Updater`, `--update`, and the old forum and git providers were removed. Optional GitHub release checks were added back separately. They are on by default and can be turned off in Settings. See [GitHub Updates](GitHub-Updates.md).

## Removed

- The built-in updater (`Meldii.Updater`, `--update`, and the version check)
- The Firefall patch check (`operator.firefall.com` and the "check for patches" setting)
- Forum, direct-download, and Git addon providers
- The "Check For Updates" button and the per-addon download icon
- One-click `melder://` installs and the registry keys they wrote
- Links that opened the old forum and addon pages
- The Help panel's forum BBCode generator
- The prompt that offered to download .NET 4.5

## Still works on your PC

- The addon library at `%LOCALAPPDATA%\Melder\addons`
- Dragging a `.zip` onto the window
- The library folder watcher (zips you copy in show up in the list)
- Enabling and disabling addons (installed under `Documents\Firefall\Addons`)
- Enabling and disabling mods (copied into the game folder, with a backup of the files they replace)
- Finding the Firefall folder (registry, Desktop and Start Menu shortcuts, or an ARES folder such as `C:\ARES35-Test`), or setting it yourself in Settings
- Launching the game. If `ARES35-Launcher.ps1` is in the game folder, Launch starts it with hidden PowerShell. Otherwise it tries `ARES-35 Launcher.cmd`, then `Play.cmd`, then Steam (`steam://run/227700`). Settings has a launch command and an arguments box if you want to paste your own line.

Startup does not crash when Firefall is not installed, or when an old settings file or forum cookie is still on disk. The cookie is ignored.

[Back to README](../README.md)

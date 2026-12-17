# GitHub Updates (Meldii & Addons)

GitHub update checks for Meldii and addons are on by default. Turn off **Check GitHub for updates** in Settings to keep Meldii fully offline. While that box is off, Meldii does not contact GitHub. Nothing is downloaded unless you ask.

## Meldii self-updates

When **Check GitHub for updates** is on, Meldii checks for a new Meldii release at startup. If there is one, it asks **Update**, **Not now**, or **View release notes**. It downloads nothing unless you click Update. After you choose Update, Meldii downloads the new copy, replaces the exe, and offers to restart. Not now leaves a note in the window for this session.

![Meldii update prompt](../Media/update-prompt.png)

## Updating addons

In `melder_info.ini`, set `URL` (or `UPDATEURL`) to `https://github.com/<owner>/<repo>`.

Users can then update one addon, or use **Update All**. Update All opens a review window, with a link to each release page, and downloads only what they confirm.

![Addon update available](../Media/addon-update-available.png)

*Check for updates shows the newer version on the addon's row, with an Update to button.*

![Review Updates window](../Media/review-updates.png)

*Update All opens Review Updates, where you choose which addons to update.*

## For addon authors

> **Use Meldii to check the version number before you share a release.** Keep an older copy of the addon zip in Meldii and click **Check for updates**. Confirm that Meldii detects the new release.
>
> Meldii compares version numbers numerically, part by part. Mixing formats breaks that. `VERSION=1.04` is read as `1.4`, while a GitHub tag `v1.0.5` is `1.0.5`. `1.04` then looks newer than `1.0.5`, so the update does not show up. Keep the format consistent, for example `1.0.4` with `v1.0.5`, or `1.04` with `v1.05`.

Publish a GitHub release whose tag matches `VERSION`. A leading `v` is fine, such as `v1.1` or `1.1`. Don't mark the release as a pre-release. Attach one `.zip` with `melder_info.ini` at the zip root.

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

![Addon Info form showing Page address](../Media/addon-info-url.png)

*In Create Addon Info, put your GitHub repo link in Page address so Meldii can check it for updates.*

[Back to README](../README.md)

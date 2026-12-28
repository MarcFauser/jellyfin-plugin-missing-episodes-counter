# Missing Episodes Counter

A plugin for Jellyfin 12 that counts missing and announced episodes as unwatched, for users who
display them.

Jellyfin counts only episodes with a file. A season without a single file therefore shows the
check mark for "watched", and the number on a tile leaves out what is missing.

Installed means on. There is no settings page.

## What it shows

| On the tile of a season or series | Meaning |
|---|---|
| Blue circle with a number, as before | All unwatched episodes are there. From 100 on it shows the number instead of "99+" |
| **Orange** circle with a number | Some of the unwatched episodes are there, some are missing |
| **Red** circle with a number | All unwatched episodes are missing |
| Check mark | Every episode is watched, missing and announced ones included |

The number is that of all unwatched episodes: available, missing and announced ones. Pointing at an
orange or red circle says how many are which: "20 available, 196 missing", in German "20 da, 196
fehlen".

An episode counts once, even if it is there in several versions under one tile, for example in 4K and
in 1080p, where Jellyfin counts the files. Watched in one version is watched. This holds for every
user.

A missing episode that is marked as watched counts as watched. That is the way out when a database
lists an episode that does not exist in a release.

Everything about missing episodes is only for users with "Display missing episodes within seasons"
switched on (user menu > Display). For everybody else an episode counts once, and nothing else
changes.

### In the apps

| | Check mark | Number and color |
|---|---|---|
| Web interface, and apps that load it from the server | corrected | yes |
| Apps with an interface of their own (Android TV, Swiftfin, Infuse) | corrected | Jellyfin's number of available files, as before |

## What counts as missing

An entry Jellyfin has for an episode without a file, except when the episode is there after all:

- in another folder of the same series,
- as the second half of a double episode,
- under another number, recognized by its id at TheTVDB, TMDB or IMDb. The TheTVDB plugin creates
  such entries when the files are numbered in another order.

A series spread over several folders has the same missing episode once in each of them. It counts
once.

Versions of a series that have a tile of their own are counted on their own: what one of them has
can be missing in the other. Under one tile, only what no version has is missing.

## What to know

- "Mark as watched" on a season or series also marks its missing episodes, but not the announced
  ones. Jellyfin does that by itself. As long as there are announced episodes, the check mark
  therefore does not appear, and the button on the page keeps offering "mark as watched".
- Only what is shown changes. The filters "Played" and "Unplayed", Next Up and the database work as
  before.
- When every episode is watched in one version but not in the other, the tile shows the check mark,
  while the page behind it still offers "mark as watched". Jellyfin keeps the watched state per file.
- Collections are not covered, only seasons and series.

## How it works

- **Server:** the plugin wraps two of Jellyfin's services, `IDtoService` and `IUserDataManager`. When
  one of them answers with a check mark for a season or series, the plugin counts the missing
  episodes and takes the check mark back if there is an unwatched one.
- **Web interface:** the plugin adds one script to the start page while the server delivers it. No
  file of the web interface is changed. The script gets its numbers from
  `GET /MissingEpisodesCounter/Counts?ids=...`.
- **When something goes wrong,** everything looks as it does without the plugin. A failed count is
  logged and Jellyfin's own answer is used.

HISTORY.md has the reasons.

## Requirements

Jellyfin 12.0 or later. Built against 12.0.0, tested with 12.4.

If the plugin list shows the status `NotSupported` after a Jellyfin update, one of the two services
has changed and the plugin has to be rebuilt against the new version. Until then Jellyfin runs
without it.

## Installing

1. In the dashboard, open **Plugins > Manage Repositories** and add this URL:

   ```
   https://raw.githubusercontent.com/MarcFauser/jellyfin-plugin-missing-episodes-counter/main/manifest.json
   ```

2. Install "Missing Episodes Counter" from the plugin list.
3. Restart Jellyfin and reload the page in the browser.

### Checking it

| Request | Expected |
|---|---|
| `GET /Plugins` (administrator) | "Missing Episodes Counter", status `Active` |
| `GET /web/` | contains `MissingEpisodesCounter/client.js` |
| `GET /MissingEpisodesCounter/Counts?ids=<id of a season>` (signed in) | `Enabled`, and `Available`, `Missing` and `ExtraFiles` for the season |

An administrator or an API key can add `&userId=<id>` to get the counts of another user.

### Updating

The server does not update the plugin by itself (`autoUpdate` is off). A new version appears in the
plugin list and is installed there by hand, followed by a restart. A page that was open meanwhile
keeps the old script until it is reloaded.

### Removing

Uninstall it in the dashboard and restart. Nothing is left behind, neither in the database nor in
the web interface.

## Building

```powershell
.\build.ps1
```

or double-click `build.cmd`. It runs the tests and writes
`dist\Jellyfin.Plugin.MissingEpisodesCounter_<version>.zip`. Needs PowerShell 7 and the .NET SDK, at
least version 10; built with 11.0.101.

Only the tests:

```powershell
dotnet test --solution Jellyfin.Plugin.MissingEpisodesCounter.slnx
```

After cloning, run `.\install-git-hooks.ps1` once.

`.\build.ps1 -Changelog '...' -Publish` creates the GitHub release, downloads it again to compare
it, and then adds the version to `manifest.json`, the file behind the repository URL.

## License

[AGPL-3.0](LICENSE)

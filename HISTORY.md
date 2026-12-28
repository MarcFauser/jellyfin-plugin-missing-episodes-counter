# History

What this plugin does and how it was built. The versioned list of changes lives in CHANGELOG.md.

## 2026-12-28 - An episode counts once

A series can be there in 4K and in 1080p under one tile. Jellyfin then counts files, so 28 episodes
showed as 56, while a missing episode counted once in any case. The two did not belong in one sum.

- **Watched in one version is watched.** Jellyfin sees the versions within one folder that way
  (`DescendantQueryHelper.IsPlayedBy`, v12.4), only not those in different folders. The other way
  round the number would not go down after watching an episode.
- **Jellyfin's number stays the base,** and the plugin only takes off the files that are too many. So
  a series without such files keeps exactly the number it had, whatever Jellyfin counts there.
- **By number, not by id.** Each version has the numbers 1 to n, also when they are sorted
  differently, so the numbers together give the right count.
- **A double episode still counts once,** as in Jellyfin. Next to a version with single files it
  stands for its first number that is not watched yet.
- **The badge is the plugin's own** for these series, in the colors of Jellyfin's. Writing the lower
  number into Jellyfin's badge would show an old number there after a failed request. It does not use
  the class names of Jellyfin's badge: `cardBuilder.updateUserData` looks for those on the tile and
  writes into the first one it finds.

Only the web interface does this. Looking for such series takes 12 ms for a page of 100.

Version 12.1 did it only for users who display missing episodes, like everything else. The same
series then had 28 episodes in one account and 56 in another, which looked like an old script in the
browser's cache. Since 12.2 it holds for every user: it has nothing to do with missing episodes.

## 2026-12-27 - First version

### The problem

Jellyfin shows a season that consists only of missing episodes as watched, and the number on a tile
leaves out what is missing.

The cause is a fixed value. `Folder.FillUserDataDtoValues` (`Folder.cs`, v12.4, lines 2067-2081)
counts the episodes that have a file. When there are none, it sets `dto.Played = true`. There is no
setting for it.

### The rules

- The number on a season or series is that of all unwatched episodes, missing and announced ones
  included.
- The color says how many of them are there: blue all, orange some, red none.
- The circle is colored and the number stays white. Orange or red digits on the blue circle have a
  contrast of 1.3 and 1.8 and cannot be read. White on `#c65d00` and `#cc3333` has 4.2 and 5.1.
- A check mark means that everything is watched, missing episodes included.
- A missing episode that is marked as watched counts as watched.
- Nothing changes for users who do not display missing episodes, and apps that cannot show the
  colors keep the number of available episodes.

### Why it is a plugin of its own

The sibling plugin JFLint is a tool for administrators. This one changes what people see.

### The server half

A plugin's services are registered after Jellyfin's own (`ApplicationHost.cs`, v12.4, lines 490 and
492), so it can wrap one of them. Wrapping `IDtoService` and setting `Played` to false is not enough:

- **`Played` is not the only sign for a check mark.** The web client also shows it for a
  `PlayedPercentage` of 100. That is what a series has when everything there is watched and more is
  announced. So the percentage goes as well.
- **Live messages take another way.** After something is marked as watched, the server sends the new
  state of the episode and of its season, made by `IUserDataManager` and not by `IDtoService`. The
  check mark would come back until the next reload. So `IUserDataManager` is wrapped as well.

No code in Jellyfin 12.4 depends on the classes behind these two interfaces. The interfaces are the
same in 12.0 and 12.4. If a later version adds a method to one of them, the plugin's assembly no
longer loads and Jellyfin marks it `NotSupported`.

This half works around one line in Jellyfin. If Jellyfin changes it, the half can go. The colors and
the full number remain.

### Counting

The count reads Jellyfin's database directly. `ILibraryManager` would need a query with full items
for each series, and it depends on `IUserDataManager`, which is wrapped here. Measured with 35,000
episodes in a local database: 32 ms for a page of 100 series, 226 ms for 600. That needs no cache.

Three things are easy to get wrong:

- **A series in several folders** has its missing episodes once in each.
- **An episode can be there under another number.** Comparing season and episode numbers does not
  find the entries the TheTVDB plugin creates when files are numbered in another order: those have a
  number no file has. They have the id of an episode that is there, so ids are compared too, as
  Jellyfin does in `SeriesMetadataService`.
- **But only within one series.** Two cuts of a show can be kept as two series, and what one of them
  has can be missing in the other.

The number of available episodes is Jellyfin's own, so a tile without missing episodes shows the
same number as before.

### The web half

The number cannot simply be changed in the server's answer: apps that cannot show the color would
then show missing episodes as if they were there. So a script in the web interface writes it, and
whoever does not load the script keeps the old number.

- **Getting the script into the page:** ASP.NET's `IStartupFilter` puts the plugin in front of the
  server's own delivery, where it adds one `script` element to the start page. No file under `web` is
  changed, so there is nothing to repeat after an update.
- **The copy in the browser:** a browser that has the page from before asks whether it is still
  current, and the server would say yes, because its file has not changed. The question is therefore
  taken out of the request, and the page gets an ETag of its own.
- **Nothing of Jellyfin's is removed from the page, only hidden.** Parts of the web interface are
  drawn by React, which fails when an element it made is gone.
- **No visible jump:** counts that are known are drawn before the browser shows the page. For
  unknown ones Jellyfin's badge is held back until the answer is there, 1.5 seconds at most.

Rejected: telling the apps apart by the name they sign in with and changing the number for the web
client only. It would have needed a list of apps, and the web client would still have had no color.

### Versions and tests

Built against Jellyfin 12.0.0, so it loads on every 12.x. Tested with the assemblies of 12.4.0. The
tests were checked with nine deliberate mistakes, one at a time. The script was tried in a browser on
a page made for it, together with the plugin's own start page filter and request.

The packed plugin was also loaded the way Jellyfin does it, next to Jellyfin's own `DtoService`,
`UserDataManager`, `BaseItemRepository` and `ItemCountService`, built from the source of v12.4, with
items they had written to an SQLite database themselves. Without the plugin the false check marks were
there, with it they were gone, in lists, in live messages and after "mark as watched".

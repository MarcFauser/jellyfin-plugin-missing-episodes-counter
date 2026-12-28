# Changelog

All notable changes to this project are documented in this file. HISTORY.md describes what the
plugin does and how it was built.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/). The major version
is the Jellyfin line the plugin is for: **12.x** for Jellyfin 12. Every commit gets a version of
its own, except the one that adds a finished release to `manifest.json`.

## [12.2.0.0] - 2026-12-28

### Changed
- An episode with several files counts once for every user, not only for those who display missing
  episodes. For the others that is the only thing the plugin changes.

### Fixed
- The badge of a series with several versions always has the colors of the theme. Until now that
  depended on the order in which the styles were loaded.
- A live message can no longer change or remove the badge of such a series.

## [12.1.0.0] - 2026-12-28

### Changed
- An episode counts once in the web interface, however many files it has. A series that is there in
  4K and in 1080p under one tile showed twice as many episodes as it has, because Jellyfin counts the
  files. Watched in one version is watched.
- `GET /MissingEpisodesCounter/Counts` answers with `ExtraFiles` as well: how many files Jellyfin's
  own number has on top.

### Fixed
- An episode whose last number is lower than its first is no longer taken for missing.

## [12.0.0.0] - 2026-12-27

### Added
- Seasons and series get their check mark only when every episode is watched, missing and announced
  ones included. This holds in every app, for users who display missing episodes.
- The web interface shows the number of all unwatched episodes: blue when they are all there, orange
  when some are missing, red when all of them are, with a tooltip that says how many are which. The
  number is shown in full instead of "99+".
- `GET /MissingEpisodesCounter/Counts` answers with the available and missing unwatched episodes of
  seasons and series.
- A missing episode counts once per series, and not at all when it is there in another folder, as
  the second half of a double episode, or under another number.
- Tests for the counting rules, the check marks, the start page and the requests.
- `build.ps1` runs the tests and packs one installable ZIP. With `-Publish` it also creates the
  GitHub release and updates `manifest.json`, the plugin repository.

# Changelog

All notable changes to this project are documented in this file. HISTORY.md describes what the
plugin does and how it was built.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/). The major version
is the Jellyfin line the plugin is for: **12.x** for Jellyfin 12. Every commit gets a version of
its own, except the one that adds a finished release to `manifest.json`.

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

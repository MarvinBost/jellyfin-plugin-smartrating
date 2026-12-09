# Changelog

All notable changes to this project are documented here.
The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the project uses [Semantic Versioning](https://semver.org/).

The section of each version is shown in Jellyfin's plugin catalog and in the GitHub release notes.

## [Unreleased]

## [1.3.0] - 2026-12-09

### Added
- **Keyword rules**: raise the age from the title's tags (TMDB keywords), for themes the national boards rate too leniently. One line per age, for example `16: teen sex comedy, nudity, rape`. Rules can only raise the age, never lower it, and match whole tags only (`sex` does not match `sussex` or `sex education`). They also apply to titles rated in a single country.
- **Simulation mode**, on by default: the titles that would be raised are listed in the logs (search for `[simulation]`) and nothing is changed. Switch to *Appliquer* once the list looks right.
- Default rules cover clearly adult themes only (sex comedies, nudity, sexual violence, torture, gore, drug addiction, suicide). Generic tags such as `violence` or `murder` are left out on purpose, because many all-audience films have them.

### Changed
- A rating written earlier by the plugin is now removed when the title no longer has enough data (for example after a keyword rule is deleted), instead of staying frozen.

## [1.2.0] - 2026-12-09

### Added
- **Upper median** method, now the default for new installations. With an even number of countries, it keeps the higher of the two middle values instead of their average, so one lenient board no longer pulls the result down (DE=16 and FR=All audiences now give 16 instead of 9). Existing installations keep their current method: select *Médiane haute* in the plugin settings and recalculate.
- **Show the computed age on the item's page** option (off by default). The age also replaces the official rating shown on the page, and that field is locked so metadata refreshes keep it. The original official rating is restored when the option is turned off, when the plugin stops managing the title, or by the *Remove computed ratings* task.

## [1.1.1] - 2026-12-09

### Fixed
- The list of ratings written by the plugin was stored in a folder whose name includes the plugin version. After an update, the plugin lost that list and treated its own ratings as manual overrides, so it never updated them again. The list now lives in `plugins/configurations/`, which does not change between versions, and the lists written by earlier versions are imported automatically.

## [1.1.0] - 2026-12-09

### Added
- Library selection: process every library or only the ones you choose. Ratings written in a library you untick are removed on the next run.
- Plugin image, description and release notes in Jellyfin's plugin catalog.

## [1.0.0] - 2026-12-09

### Added
- Parental rating computed from the TMDB certifications of several countries (FR, DE, US, GB by default).
- Median or maximum strategy, rounded up to the next level offered in Jellyfin user profiles.
- Rating written to the item's custom rating, which takes precedence over the official rating and survives metadata refreshes.
- Series ratings apply to all their seasons and episodes.
- Automatic processing of new and refreshed items, plus a nightly scheduled task.
- Custom ratings typed by hand are never overwritten.
- "Remove computed ratings" task to restore the official ratings before uninstalling.

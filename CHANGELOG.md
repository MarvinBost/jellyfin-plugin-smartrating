# Changelog

All notable changes to this project are documented here.
The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the project uses [Semantic Versioning](https://semver.org/).

The section of each version is shown in Jellyfin's plugin catalog and in the GitHub release notes.

## [Unreleased]

## [1.5.0] - 2026-12-10

### Added
- **Country labels on the item's page** (on by default, used with *Show the computed age on the item's page*): the age is shown with the rating labels of the library's metadata country instead of a bare number. France: `Tous publics`, `-10`, `-12`, `-16`, `-18`; USA: `G`, `PG`, `PG-13`; Germany: `FSK-0` to `FSK-18`; UK: `GB-U`, `GB-12A`, `GB-18`. When the country has no rating for the computed age (13 in France, for example), the number is shown, so the page always matches what the profile allows. Jellyfin reads every label with the same age. Parental filtering itself does not change: it still uses the custom rating.

## [1.4.1] - 2026-12-10

### Changed
- Keyword rules: `torture` removed from the default rules. It is put on too many all-audience films (*L'Aile ou la Cuisse*, *Indiana Jones and the Temple of Doom*). Unchanged 1.4.0 default rules are replaced automatically; edited rules are kept.

### Fixed
- A title saved by the plugin was processed a second time right away, because Jellyfin reports the save as a change. Its log lines appeared twice.
- The end-of-task log line showed empty quotes (`Smart Rating terminé"" : …`).

## [1.4.0] - 2026-12-09

Calibrated on a real library of 1,150 titles.

### Added
- **Ten countries by default**: FR, DE, US, GB, NL, IE, AU, BR, ES and CA. With ten opinions, one very lenient board (often France) or one very strict board (the US, where R becomes 18) weighs much less. For example, *Pretty Woman*, *Rain Man* and *Good Will Hunting* go from 16 to 12, while *American Pie* reaches 16 from the countries alone. Installations still on the old default (`FR,DE,US,GB`) are switched automatically; a custom list is kept.
- **Corrected rating table**, checked before Jellyfin's own tables. Jellyfin 12.2 rates the Australian `PG` and `M` as 15, the Irish `PG` as 12 and the Spanish `7` as 11; they now count as 8, 13, 8 and 7. Greek and Hong Kong ratings, unknown to Jellyfin, are recognized too.
- **Fallback to every country** (on by default): when the selected countries give too few ratings, as for many French comedies, every certification known to TMDB is used.
- **Strict** method (75th percentile): the age that at least a quarter of the countries consider necessary. Optional, between the upper median and the maximum.
- **Simulation mode** for the whole plugin: ages are computed and logged (`[simulation] Title: 12 -> 16`) without changing anything, to check a new setting before applying it.
- Each update is now logged with the previous and the new age (`Title: 12 -> 16 (details)`).

### Changed
- Keyword rules: `torture` lowered to 14 and `suicide` to 12, because family films carry them too (*L'Aile ou la Cuisse*, *Le Grand Bleu*); added `sexual abuse`, `strip club`, `prostitute`, `prostitution` and `erotic thriller` at 16. Unchanged 1.3.0 default rules are replaced automatically; edited rules are kept.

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

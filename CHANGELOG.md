# Changelog

All notable changes to this project are documented here.
The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the project uses [Semantic Versioning](https://semver.org/).

The section of each version is shown in Jellyfin's plugin catalog and in the GitHub release notes.

## [Unreleased]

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

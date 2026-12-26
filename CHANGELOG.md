# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.0.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## 1.3.0 - Unreleased

### Added

- Support for the `platforms` field in mobro_plugin_config.json (`windows`, `linux`). `marketplace-publish` publishes the
  plugin for these platforms, and marks the others as not supported
- `publish` creates one .zip file for Windows and Linux if the plugin lists both platforms, with the native libraries of
  its NuGet packages for both. This also works if the project sets a `RuntimeIdentifier`
- `publish` and `marketplace-publish` show the platforms of the plugin. Without the `platforms` field, plugins are built
  and published for Windows as before

- Plugins for a Windows SDK version or with Windows Forms can be built on Linux as well

### Changed

- The temporary build directory has a random name and can only be accessed by the current user
- `install` stops before replacing the installed version if the plugin does not support the operating system of this PC

## 1.2.1 - 2026-12-22

### Fixed

- Tags are optional and configuration is no longer reported as invalid on missing tags fields
- `marketplace-update-logo`, `marketplace-update-store-page` and `marketplace-update-install-notice` no longer also run
  `marketplace-update-info` and prompt for the general plugin information
- `publish` and `install` no longer fail if the path to the project contains spaces
- `marketplace-publish` no longer updates the plugin's marketplace data if the version already exists
- `marketplace-publish` no longer updates unchanged plugin data if e.g. the homepage is not set
- `marketplace-publish` no longer removes the plugin's marketplace tags if the plugin configuration has no tags
- `marketplace-publish` no longer aborts uploads that take longer than 100 seconds
- `marketplace-publish` checks the logo, store page and install notice files before creating a new plugin
- `install` no longer replaces an installed plugin without asking if the response from MoBro can't be read
- `publish` keeps an existing .zip file if the build fails
- The CLI no longer fails to start if only a newer .NET version than 10 is installed
- Accept plugin and SDK versions without a third number (e.g. `1.2`) and show a clear message for invalid versions

## 1.2.0 - 2026-08-02

### Added

- Auto-detect and use logo file during plugin publishing if present
- Auto-detect and use marketplace.md during plugin publishing if present
- Auto-detect and use install_notice.md during plugin publishing if present

### Fixed

- Correctly resolve localized strings used in mobro_plugin_config.json
- Update plugin data also if tags or repository url have changed when publishing a new version
- Return a non-zero exit code on errors (e.g. failed commands or invalid arguments) instead of always exiting with 0
- Leaving the tags prompt blank in `marketplace-update-info` no longer clears the plugin's existing tags

## 1.1.0 - 2026-04-04

### Added

- Automatically parse homepage, repository and tags from the mobro_plugin_config.json file
- Support for plugin dependencies when publishing a new plugin version
- Support for install notice when publishing a new plugin
- Command to update the install notice of an already existing plugin

### Changed

- Changed target framework to net10.0
- Updated dependencies

## 1.0.2 - 2025-05-15

### Added

- Read the display name and description directly from mobro_plugin_config.json instead of manual input
- Update plugin data if changed when publishing a new version

### Fixed

- Setting the plugin logo was not possible due to the wrong HTTP method being used

## 1.0.1 - 2025-05-13

### Fixed

- Fixed the name of the generated .exe by renaming the project to reflect the assembly name

## 1.0.0 - 2025-04-28

### Added

- Add build info file to published plugin
- Set min sdk version when publishing to marketplace

### Changed

- Removed net7.0 target

## 0.2.0 - 2024-09-03

### Added

- Support for tags when creating a new marketplace item
- Support for homepage and repository urls
- Command to update the information of an already existing plugin
- Command to update the logo of an already existing plugin
- Command to update the store page of an already existing plugin
- Support for net8.0

## 0.1.0 - 2023-09-01

Initial public release

# Divine Engine changelog

## Unreleased

### Added

- Generic JSON configuration storage with caller-provided defaults and validation.
- Explicit load outcomes for loaded, missing and invalid configuration files.
- Preservation of malformed or invalid settings files while using safe defaults.
- Validated saves using a flushed temporary file and same-directory replacement.
- Desktop sample settings for window title, dimensions and frame-rate preference.
- Headless configuration tests for missing, valid, malformed, null, invalid and saved settings.

### Changed

- The desktop sample restores its saved frame-rate preference and saves it after a clean exit.
- Development documentation records Phase 1, Milestone 7 behavior and limitations.

# Divine Engine development

**Phase 1, Milestones 1–6 are complete. Milestone 7 (configuration management) is in progress.** The current branch adds a reusable JSON configuration store and connects it to the desktop sample. Do not start Phase 2 until this milestone is verified and approved.

## Configuration management

The core configuration store is a package-free JSON API with a caller-provided defaults factory and optional validator. Loads distinguish valid, missing and invalid files. Missing files return fresh defaults without writing. Malformed JSON, JSON null and validation failures return defaults with a diagnostic while preserving the original file. Ordinary filesystem errors propagate.

Saves validate before touching disk, create parent directories, write and flush a temporary file beside the destination, then replace the destination. Failed writes propagate errors. The store is intended for one process; concurrent writers are last-writer-wins.

The desktop sample stores title, initial dimensions and frame-rate preference at %LOCALAPPDATA%/Divine.Engine/window.json. F2 changes the active frame-rate mode; the final selection is saved after a clean exit. Invalid settings are logged, defaults are used for that run, and the invalid file is not overwritten.

## Project structure

| Path | Purpose |
| --- | --- |
| src/Divine.Engine/ConfigurationStore.cs | Generic JSON settings load, validation and atomic save |
| tests/Divine.Engine.Tests/ConfigurationStoreTests.cs | Configuration behavior tests |
| samples/Divine.Window/WindowConfiguration.cs | Validated sample settings |
| samples/Divine.Window/Program.cs | Settings load/save integration |
| ROADMAP.md | Approved milestone sequence |
| ARCHITECTURE.md | Ownership and design decisions |
| README.md | Build, run and configuration instructions |
| CHANGELOG.md | Unreleased changes |

## Build and test

Install the .NET 10 SDK. From the repository root run:

```sh
dotnet restore Divine.Engine.slnx
dotnet build Divine.Engine.slnx --configuration Release --no-restore
dotnet test Divine.Engine.slnx --configuration Release --no-build
```

Run python3 .github/check_docs.py for root documentation link checks. The desktop smoke check requires Xvfb, Mesa software OpenGL and python3-xlib.

## Limitations

- The sample saves its frame-rate preference after a clean exit; forced termination can lose the latest preference.
- Invalid settings are preserved, not auto-renamed or deleted.
- Atomic replacement depends on same-directory filesystem rename semantics. This is not a multi-process settings database.
- Windows behavior still needs confirmation on the original Windows checkout. Inspect its Git status and synchronize safely before local testing.

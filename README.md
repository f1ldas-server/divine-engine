# Divine Engine

Divine Engine is a custom C# engine for large-scale 3D simulations. Its first application is Divine Syntax. The engine owns reusable systems; game rules belong in the game repository.

## Build and test

Install the .NET 10 SDK. Run from the repository root:

```sh
dotnet restore Divine.Engine.slnx
dotnet build Divine.Engine.slnx --configuration Release --no-restore
dotnet test Divine.Engine.slnx --configuration Release --no-build
```

## Configuration

The core library includes ConfigurationStore<T>, a package-free JSON settings store. Supply a defaults factory and optional validator. Missing files return defaults without creating a file. Invalid JSON or invalid settings return defaults with a diagnostic and preserve the original file. Save validates settings and writes a flushed temporary file before replacing the destination.

The sample stores its window settings at %LOCALAPPDATA%/Divine.Engine/window.json. It remembers the window title, dimensions and frame-rate preference. Press F2 to cycle frame-rate modes; the selected mode is saved when the sample exits cleanly.

## Open the sample window

With the .NET 10 SDK and an OpenGL 3.3 core-capable driver, run:

```sh
dotnet run --project samples/Divine.Window --configuration Release
```

The sample opens a resizable 1280 × 720 window. Its title displays FPS, frame time and pacing mode. F2 cycles through VSync, 60 FPS, 144 FPS, uncapped and VSync.

## Logs and input

On Windows open %LOCALAPPDATA%/Divine.Engine/Logs. Logs include lifecycle events and handled errors. Mouse wheel cycles cursor shapes; Home restores the pointer; F1 shows Help; Tab toggles capture; Escape releases capture.

## Documentation

See DEVELOPMENT.md for current status, ARCHITECTURE.md for design decisions, ROADMAP.md for milestones and CHANGELOG.md for unreleased changes.

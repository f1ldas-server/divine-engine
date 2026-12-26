# Divine Engine architecture

## Ownership

Divine Engine provides reusable rendering, physics, input, audio, assets, simulation infrastructure, procedural generation, scripting and development tools. Divine Syntax depends on Divine Engine. The engine builds and tests without a game checkout.

## Configuration management

ConfigurationStore<T> is a dependency-free core service for small application settings. The caller supplies a defaults factory and may supply a validator. Load results identify valid, missing and invalid files. A missing file returns fresh defaults without creating a file. Invalid JSON, JSON null, unsupported JSON values and validator failures return defaults with a diagnostic while preserving the original invalid file. Ordinary filesystem errors propagate to the host.

Save validates before disk mutation. It serializes to a unique temporary file in the destination directory, flushes it, closes it, and replaces the destination by a same-directory move. Temporary files are cleaned up after failures. The store is intended for one process and does not coordinate concurrent writers.

The desktop sample persists its title, initial dimensions and frame-rate preference in local application data. It saves the selected frame-rate mode after a clean run. If settings are invalid, it logs the diagnostic, uses defaults and does not overwrite the source file during that run.

## Application lifecycle

EngineApplication runs on the calling thread. Each instance can run once. A stop or cancellation before initialization skips callbacks. Once initialization begins, shutdown runs exactly once, including after partial initialization. Execution and shutdown failures are preserved in order.

## Logging

EngineLogger delivers UTC timestamps, severity, messages and original exceptions to independent outputs. The default threshold is Information. Output failures do not prevent delivery to other outputs.

## Desktop window

Divine.Engine.Desktop owns OpenTK. The window host creates an OpenGL 3.3 core context, processes native events, tracks framebuffer size, suspends while minimized and disposes native resources on its owning thread.

## Frame timing

FrameClock uses monotonic timestamps after successful swaps. FrameRateLimit supports VSync, uncapped presentation and software caps. Simulation time remains independent of rendering.

## Input and cursors

InputState tracks transitions, held state, pointer motion and scrolling. Focus loss releases held inputs and capture. The desktop layer embeds the Moga White cursor theme.

## Simulation and presentation

- Simulation owns authoritative state and time. Physics uses defined simulation steps; rendering consumes state for presentation.
- Keep astronomical coordinates precise and convert to camera-relative coordinates at the rendering boundary.
- Rendering detail and simulation detail are separate choices.

## Integration and validation

Expose engine services through a public C# API. Keep OpenGL calls inside rendering and BepuPhysics integration inside physics. Keep headless logic tests separate from GPU-dependent checks.

# Divine Engine changelog

## Unreleased

### Added

- Resizable OpenTK desktop window with an OpenGL 3.3 core context, framebuffer-aware viewport and lifecycle-managed shutdown.
- [Divine.Window](samples/Divine.Window/Divine.Window.csproj) launcher and a virtual-display check for window creation, presentation, resize and close.
- [EngineApplication](src/Divine.Engine/EngineApplication.cs) with startup, synchronous updates, cooperative stop requests, cancellation and guaranteed shutdown after initialization begins.
- Eleven headless lifecycle tests, including partial startup cleanup and simultaneous execution and shutdown failures.
- [Divine.Engine.slnx](Divine.Engine.slnx) with a .NET 10 class library versioned 0.1.0, a stable SDK selection policy and a headless MSTest project.
- Assembly checks for the target framework, library output and direct references to game or test assemblies.
- Initial README, development status, phased roadmap and architecture decisions for the simulation engine and its public API boundary.
- Git ignore rules for Visual Studio settings, .NET output, test and profiling artifacts, local environment overrides and certificate bundles.
- [Contributor instructions](AGENTS.md) for milestone approval, engine API ownership, Git synchronization, focused verification and handoff.
- [GitHub Actions CI](.github/workflows/ci.yml) checks documentation and runs .NET 10 restore, Release build and headless tests for the engine solution.

### Changed

- Documented the verified repository state, local checks and steps for safely updating the Windows checkout.

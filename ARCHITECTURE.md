# Divine Engine architecture

## Ownership

Divine Engine will provide reusable rendering, physics, input, audio, assets, simulation infrastructure, procedural generation, scripting and development tools. The dependency direction is **Divine Syntax → Divine Engine**. The engine must build and run its own tests without a game checkout.

## Project boundary

[Divine.Engine.slnx](Divine.Engine.slnx) groups the library under `src` and its tests under `tests`. The SDK builds `Divine.Engine.dll` with the version defined in its project file. The library has no package dependencies. The test project references the library directly and owns the test packages. This keeps the first build independent of any window system, GPU or game checkout.

## Application lifecycle

[EngineApplication](src/Divine.Engine/EngineApplication.cs) runs on the thread that calls `Run`. Use a fresh instance per lifetime. An atomic guard rejects repeated, concurrent or recursive calls before they can start a second loop.

1. If a stop or token cancellation is already visible at startup, return without callbacks. The run is still consumed.
2. Call `OnInitialize` once. The application owns the resources it acquires.
3. Check the stop flag and cancellation token before each `OnUpdate`. Any thread may call `RequestStop` repeatedly. The active callback must return before shutdown can begin.
4. Once initialization starts, always invoke `OnShutdown` exactly once on the same thread. Cleanup must tolerate partial initialization. A single failure propagates to the caller. If cleanup also fails, an `AggregateException` carries the original failure first and the cleanup error second.

The loop is unpaced. A callback that never returns will delay shutdown indefinitely. An update does not imply a rendered frame or a fixed interval of simulation time.

## Simulation and presentation

- The simulation owns time and authoritative state. Pause, time acceleration and fixed steps belong to the simulation clock. Camera movement and frame rate must not advance the world.
- Physics updates bodies and constraints at defined simulation steps. Rendering consumes state for presentation. Input and debug tools request changes through public operations.
- Keep world coordinates precise at astronomical scales. Convert to camera-relative coordinates at the rendering boundary in the astronomical systems phase.
- Rendering detail and simulation detail are separate choices. An off-screen world can still advance. The engine schedules work at different levels of detail, while the game defines what an aggregate model preserves.

## Integration and validation

Expose engine services through a public C# API. Keep OpenGL calls inside rendering and BepuPhysics integration inside physics. Introduce each boundary with its first tested use.

Use an adjacent project reference for local integration once projects exist. For reproducible builds, the game records the exact tested engine commit. Document migration steps for breaking API changes. Validate engine changes first, then test the game against that revision.

Keep headless logic tests separate from checks that need an OpenGL context or physical GPU. Profile on the target laptop before committing to performance budgets.

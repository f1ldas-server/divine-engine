# Divine Engine changelog

## Unreleased

### Added

- Sample [circular and elliptical orbits](README.md#orbits) in double precision and play the planet and moon system with Space in F10.

- Render distant spheres with [camera-relative projection and logarithmic depth](README.md#astronomical-rendering). F10 shows a planet and moon, a low horizon and a partial eclipse.

- Add [floating origins](README.md#floating-origin) with automatic and manual recentering, a shift counter in F6 and optional rigid-body translation between steps.

- Add [double precision](README.md#double-precision) world positions and vectors, local conversion and a comparison at 150 billion metres in F6. Press **P** or launch with `--precision`.

- Fly from orbit through the atmosphere to the coast and back in [F9](README.md#fly-from-space-to-the-surface). Add a reversible planet camera path and radial queries against the finest spherical terrain triangles.

- Improve [local water physics](README.md#local-water-physics) with position-based density constraints, impact refinement, displacement buoyancy, drag, spray, foam and ripples. The F8 ball now drops from rest. Existing SPH callers remain compatible.

- Render oceans and simulate local splashes in [F8](README.md#water). Add shared wave and shading functions, fixed-step SPH with sphere interaction, in-place RGBA8 texture updates and a combined water benchmark.

- Render planetary atmospheres with Rayleigh and Mie scattering, sunlight attenuation and a planet shadow. In F7, press **H** for the horizon, **T** for sunset and **A** to compare the scene without air.

- Generate spherical terrain from seeded 3D noise with matching positions and normals across all six faces. Press **F7** to orbit a planet, inspect patch boundaries and compare the terrain with a smooth sphere.

- Generate reduced terrain meshes with full-resolution edges. F6 selects three detail levels automatically. Use **B** to color them and **D** to compare triangle counts at full detail. The wireframe uses an optional geometry shader to show the stitched edges.

- Build indexed 3D terrain meshes with matching heights and normals across chunk boundaries. Press **F6** to orbit the landscape and inspect triangles and chunk edges.

- Generate terrain chunks with matching edges and reuse overlapping chunks as the active region moves. Press **F5** to inspect chunk coordinates, movement and shared boundaries.

- Generate seeded 2D and 3D terrain noise in the core library. Press **F4** in the sample to compare seeds, octave counts, shaded relief and grayscale.

- Inspect live physics wireframes, velocity, joints and contacts with **F3** in the sample. Pause, step, reset or orbit the scene. Applications can collect the same debug lines without a window.

- Set uniform gravity per physics world. Gravity defaults to zero. Changing it wakes resting bodies and affects dynamic motion on the next step.

- Connect rigid bodies with fixed distances, distance limits, ball-and-socket joints, hinges and welds. Removing a body releases all of its joints.

- Cast rays against shaped bodies. Query the nearest hit or all hits in distance order, optionally ignoring one body.

- Read contact points and per-pair begin, persist and end events after each physics step. Resting pairs retain their contacts while asleep.

- Reusable sphere, box, capsule and cylinder collision shapes. Dynamic bodies can derive rotational inertia from geometry and mass.

- Dynamic and kinematic rigid bodies with editable poses and velocities, linear and angular impulses for dynamic bodies, and safe removal.

- Optional headless physics library with BepuPhysics v2. Each `PhysicsWorld` owns its resources and advances one fixed interval per explicit step.

- Headless ECS benchmarks for entities, components, queries, scheduled updates, lifecycle callbacks and JSON snapshots. CI verifies the workloads separately from timing runs.

- Versioned JSON snapshots for live ECS entities and named components. Loads rebuild entity references in a fresh registry. File saves preserve the previous snapshot when serialization fails.

- ECS systems can initialize in dependency order and shut down in reverse. Partial startup failures trigger cleanup, and a group can restart with its existing entities and components.

- ECS systems can declare prerequisites. The scheduler uses registration order to break ties and rejects circular dependencies before any system runs.

- Reusable ECS queries with required and excluded component types, single-ID matching and checks for membership changes during iteration.

- Each entity registry now runs registered ECS systems in order with a caller-supplied simulation interval. Systems can change entities and components, and a failed update leaves the group available for recovery.

- Typed component stores for entities. Attach, read, update and remove struct values independently. Destroying an entity clears all its components before its slot is reused.

- Runtime entity IDs and a headless registry for creating, validating and releasing them. A reused slot receives a new generation, so stale references cannot delete its new occupant.

- The globe camera now travels past the cloud layer to local terrain and an illustrated interior. Press P in the globe view for an automatic descent or use the wheel to travel either way.

- Screen-space mesh level of detail with frustum culling, a configurable switching margin and support for instanced batches.
- Press C then G to explore a globe with 108 moons. Press B to see detail colors and D to compare triangle counts with full detail.

- Indexed mesh instancing with a transform and four custom values per copy. The tower scene can draw the entire visible batch in one call.
- Press I in the tower scene to compare instanced and individual draws. The title now tracks instances and draw calls separately.

- Indexed mesh bounds and optional frustum culling for camera draws. Shadow maps now skip casters outside individual light layers.
- Press C then V to orbit 441 towers. Press F to toggle culling and compare submitted draws in the window title.

- Filtered shadow maps for directional and point lights. The desktop sample reuses depth layers while the lights and cube stay still.
- Press H while lighting is enabled to toggle shadows and P to move the sun and lamps together.

- Optional mesh normals and reusable diffuse lighting with ambient color, a directional light and up to four colored point lights.
- Press L in the 3D demo to toggle lighting and P to start or pause the orbiting lamps. The mesh vertex stride is now 44 bytes. Rebuild consumers that assume the previous 32-byte layout.

- Reusable unlit materials with an RGBA tint and optional texture. Shader programs validate the material uniforms before binding.
- Press 1, 2 or 3 in the 3D demo to switch between Sunset, Lagoon and Magma. Press T for solid colors.

- Perspective camera with a configurable lens, look-at view, shader matrix uniforms and optional depth testing.
- Press C in Divine.Window to orbit a textured cube above a grid. Tests cover projection, clipping, depth, camera controls and switching back to 2D.

- Static RGBA8 textures from image streams or pixel arrays, optional mesh UVs and named shader sampler bindings.
- Press T in the desktop sample to toggle a pixel-art sunset on either mesh. Tests cover image orientation, alpha, texture units and resource cleanup.

- Static indexed meshes with XYZ positions, RGB colors, validation and explicit OpenGL resource cleanup.
- The sample now draws the original triangle through mesh buffers. Press M to switch to a gem with shared vertices.
- Mesh validation, OpenGL resource lifetime tests and a virtual-display check for facet colors and shape switching.

- OpenGL 3.3 vertex and fragment programs with compiler and linker diagnostics, scalar float uniforms and explicit disposal.
- Window callbacks for graphics setup, drawing and shutdown. The sample draws a shaded triangle that keeps its shape when resized.
- Headless shader validation, OpenGL lifecycle tests and virtual-display pixel checks.

- Validated JSON settings with explicit load outcomes and same-directory replacement.
- Configurable sample title and startup size, persistent F2 frame limit and recovery from invalid or inaccessible settings.
- Configuration tests and a virtual-display check for persistence across launches and preservation of invalid files.

- Optional per-application logging with UTC timestamps, severity filtering, multiple outputs and stage-specific errors.
- Local session logs, standard error reporting and a Windows error dialog for the desktop sample.
- Headless diagnostics tests and virtual-display checks for startup failure and unavailable file logging.
- Desktop frame count, delta and FPS measurements with optional title bar statistics. F2 cycles between VSync, 60 FPS, 144 FPS and uncapped presentation in the sample.
- Five clock tests and a virtual-display check for FPS reporting and mode switching.
- Keyboard and mouse transitions, held state, pointer motion, two-axis scrolling and capture with automatic release on focus loss.
- Moga White client-area cursors by moyash, including both animations. The desktop sample supports wheel selection, temporary cursor overrides and capture controls.
- Headless input tests and a virtual-display check for native input and cursor behavior.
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

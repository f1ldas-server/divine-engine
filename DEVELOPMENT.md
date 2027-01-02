# Divine Engine development

**Phase 6, Milestone 4 (orbits) is complete.** [Sample an orbit](README.md#orbits) or explore the system in F10. Read [AGENTS.md](AGENTS.md) before making changes.

Run `dotnet run --project samples/Divine.Window -c Release -- --astronomy`. Use **Space** to play or pause, **1–3** to switch views, **T** to translate and **R** to reset. No new packages, game changes or migration steps. **Phase 6, Milestone 5 (coordinate frames) awaits approval.**

## Repository contents

| Path | Purpose |
| --- | --- |
| [Divine.Engine.slnx](Divine.Engine.slnx) | Visual Studio and CLI solution |
| [global.json](global.json) | Stable .NET 10 SDK selection |
| [Engine project](src/Divine.Engine/Divine.Engine.csproj) | Class library with no package or game dependencies |
| [Kepler orbits](src/Divine.Engine/Astronomy/KeplerOrbit.cs) and [tests](tests/Divine.Engine.Tests/KeplerOrbitTests.cs) | Relative position and velocity, signed time, conservation and validation |
| [Astronomical camera](src/Divine.Engine/Rendering/AstronomicalCamera.cs) and [renderer](src/Divine.Engine.Desktop/Rendering/AstronomicalRenderer.cs) | Double-precision projection, bounded quads and logarithmic surface depth |
| [Astronomy viewer](samples/Divine.Window/AstronomyDemo.cs) and [shading](samples/Divine.Window/AstronomyDemo.Surface.cs) | F10 system, horizon, partial eclipse and common translation |
| [Projection tests](tests/Divine.Engine.Tests/AstronomicalCameraTests.cs) and [depth tests](tests/Divine.Engine.Tests/AstronomicalRendererTests.cs) | Apparent size, culling, translation, surface ordering and local depth reset |
| [Floating origin](src/Divine.Engine/Astronomy/FloatingOrigin.cs) | Follow a focus, recenter, convert positions and translate cached points |
| [Origin tests](tests/Divine.Engine.Tests/FloatingOriginTests.cs) and [physics tests](tests/Divine.Engine.Tests/PhysicsOriginTests.cs) | Thresholds, travel, overflow, joints, queries and contact history |
| [World positions](src/Divine.Engine/Astronomy/WorldPosition.cs) and [vectors](src/Divine.Engine/Astronomy/Vector3d.cs) | Double-precision points, displacements and local conversion |
| [Precision tests](tests/Divine.Engine.Tests/DoublePrecisionTests.cs) | Centimetre offsets, chunk seams, vector arithmetic, range handling and ECS snapshots |
| [Terrain noise](src/Divine.Engine/Terrain/TerrainNoise.cs) | Immutable seeded value noise with configurable frequency and octave weights |
| [Noise tests](tests/Divine.Engine.Tests/TerrainNoiseTests.cs) | Reference samples, continuity, bounds, thread safety and validation |
| [Noise preview](samples/Divine.Window/NoiseDemo.cs) | Parallel field generation, controls and both display modes |
| [Chunk grid](src/Divine.Engine/Terrain/TerrainChunkGrid.cs) | Signed chunk coordinates, immutable sampled heights and world mapping |
| [Chunk window](src/Divine.Engine/Terrain/TerrainChunkWindow.cs) | Bounded region, overlap reuse, generation and eviction |
| [Chunk tests](tests/Divine.Engine.Tests/TerrainChunkTests.cs) | Shared samples, boundaries, movement, snapshots, failure recovery and limits |
| [Chunk preview](samples/Divine.Window/ChunkDemo.cs) | F5 navigation, coordinates and reuse indicators |
| [Terrain mesh](src/Divine.Engine/Terrain/TerrainMesh.cs) | Local vertices, normals, texture coordinates, triangle indices and bounds |
| [Terrain mesh tests](tests/Divine.Engine.Tests/TerrainMeshTests.cs) | Geometry, seams, validation and OpenGL upload |
| [Terrain LOD tests](tests/Divine.Engine.Tests/TerrainLodTests.cs) | Interior reduction, boundary topology, mixed levels, selection and stride limits |
| [Terrain viewer](samples/Divine.Window/TerrainDemo.cs) | F6 orbit controls, shadows, automatic detail selection, mesh reuse and overlays |
| [Spherical terrain](src/Divine.Engine/Terrain/SphericalTerrain.cs) | Cube-face projection, radial displacement, continuous sampling and normals |
| [Spherical terrain tests](tests/Divine.Engine.Tests/SphericalTerrainTests.cs) | Closed topology, mixed levels, seed consistency, sampling and validation |
| [Sphere viewer](samples/Divine.Window/SphereDemo.cs) | F7 orbit and horizon views, daylight presets, atmosphere, face colors and patch boundaries |
| [Atmosphere profile](src/Divine.Engine/Rendering/PlanetAtmosphere.cs) | Molecular and aerosol density, sunlight transmission and planet shadow |
| [Atmosphere map](src/Divine.Engine.Desktop/Rendering/AtmosphereMap.cs) | Cached sunlight texture, shader binding and view-ray scattering |
| [Atmosphere tests](tests/Divine.Engine.Tests/AtmosphereTests.cs) | Analytical transmission, sun angles, input validation and framebuffer comparisons |
| [Ocean shader](src/Divine.Engine.Desktop/Rendering/OceanShader.cs) | Radial and planar waves, surface normals, depth and reflection |
| [Fluid solver](src/Divine.Engine.Physics/SphFluid.cs) | Fixed-step SPH and sphere interaction |
| [Position-based fluid](src/Divine.Engine.Physics/PositionBasedFluid.cs) | Density projection, adaptive subdivision, buoyancy and drag |
| [Fluid spray](src/Divine.Engine.Physics/FluidSpray.cs) | Droplet motion and decaying foam |
| [Ripple field](samples/Divine.Window/RippleField.cs) | Damped wave propagation driven by the local fluid |
| [Position-based fluid tests](tests/Divine.Engine.Tests/PositionBasedFluidTests.cs) | Calm water, cap volume, drag, refinement, spray and rebound |
| [Water tests](tests/Divine.Engine.Tests/WaterTests.cs) | Validation, repeatability, confinement, impulse exchange and impact |
| [Water viewer](samples/Divine.Window/WaterDemo.cs) | F8 clock, planet and [local surface](samples/Divine.Window/SplashView.cs) |
| [Water benchmark](samples/Divine.Window/WaterBenchmark.cs) | Local ocean, impact and GPU timing |
| [Planet approach](src/Divine.Engine/Rendering/PlanetApproach.cs) | Reversible camera poses with terrain and wave clearance |
| [Flight viewer](samples/Divine.Window/FlightDemo.cs) | F9 automatic travel, steering, manual control and lighting |
| [Approach tests](tests/Divine.Engine.Tests/PlanetApproachTests.cs) | Triangle intersections, poles, seams, continuity, clearance and reversal |
| [Terrain tile](samples/Divine.Window/TerrainTile.cs) | Mesh ownership, detail selection and shadow casters shared by F6 and F7 |
| [Height map renderer](samples/Divine.Window/HeightMapView.cs) | Texture encoding, grayscale and shaded relief for F4 and F5 |
| [Sample canvas](samples/Divine.Window/SampleCanvas.cs) | Instanced lines and labels shared by the physics and terrain views |
| [Physics project](src/Divine.Engine.Physics/Divine.Engine.Physics.csproj) | Headless .NET 10 library containing the BepuPhysics dependency |
| [Physics world](src/Divine.Engine.Physics/PhysicsWorld.cs) | Fixed interval, explicit steps, gravity settings and simulation resource ownership |
| [Rigid bodies](src/Divine.Engine.Physics/RigidBody.cs) | Dynamic and kinematic motion, pose, velocity, impulses and lifetime |
| [Rigid body tests](tests/Divine.Engine.Tests/RigidBodyTests.cs) | Public API checks for motion, invalid inputs, storage growth, removal and world ownership |
| [Collision shapes](src/Divine.Engine.Physics/CollisionShape.cs) | Immutable geometry, dimension checks and inertia calculation |
| [Collision shape tests](tests/Divine.Engine.Tests/CollisionShapeTests.cs) | Impact distances, orientation, inertia, shape reuse and invalid inputs |
| [Simulation callbacks](src/Divine.Engine.Physics/SimulationCallbacks.cs) | Gravity integration and contact policy |
| [Gravity tests](tests/Divine.Engine.Tests/GravityTests.cs) | Free fall, world isolation, kinematic motion, gravity changes, sleep, contacts, joints and validation |
| [Debug lines](src/Divine.Engine.Physics/PhysicsWorld.Debug.cs) | Selectable body, velocity, constraint and contact layers |
| [Debug tests](tests/Divine.Engine.Tests/PhysicsDebugTests.cs) | Wireframe dimensions, filtering, lifetime, sleep, contact and joint checks |
| [Physics demo](samples/Divine.Window/PhysicsDemo.cs) and [viewer](samples/Divine.Window/PhysicsView.cs) | Fixed-step sample, controls, instanced wireframes and counters |
| [Contact data](src/Divine.Engine.Physics/PhysicsContact.cs) | Public contact geometry, pair phases and events |
| [Contact tracker](src/Divine.Engine.Physics/ContactTracker.cs) | Per-world point collection and pair history |
| [Contact tests](tests/Divine.Engine.Tests/PhysicsContactTests.cs) | Geometry, separation, sleeping pairs, handle reuse and read-only views |
| [Raycast results and handler](src/Divine.Engine.Physics/RaycastHit.cs) | World-space hit data, body exclusion and hit ordering |
| [Raycast tests](tests/Divine.Engine.Tests/RaycastTests.cs) | Primitive intersections, range, ordering, pose changes and body lifetime |
| [Physics constraints](src/Divine.Engine.Physics/PhysicsConstraint.cs) | Joint kinds, endpoints and lifetime |
| [World joint operations](src/Divine.Engine.Physics/PhysicsWorld.Constraints.cs) | Joint creation, solver settings, validation and cleanup |
| [Constraint tests](tests/Divine.Engine.Tests/PhysicsConstraintTests.cs) | Motion, anchor transforms, removal, ownership and compatibility with contacts and raycasts |
| [Physics tests](tests/Divine.Engine.Tests/PhysicsWorldTests.cs) | Stepping, motion, impact, isolation and disposal |
| [Benchmark project](benchmarks/Divine.Engine.Benchmarks/Divine.Engine.Benchmarks.csproj) and [runner](benchmarks/Divine.Engine.Benchmarks/Program.cs) | Headless .NET 10 measurements and command-line options |
| [Registry benchmarks](benchmarks/Divine.Engine.Benchmarks/RegistryBenchmarks.cs) | Entity creation and turnover, components, queries, scheduled updates and snapshots |
| [System benchmarks](benchmarks/Divine.Engine.Benchmarks/SystemBenchmarks.cs) | Chain construction, cached dispatch and lifecycle callbacks |
| [Workload checks](benchmarks/Divine.Engine.Benchmarks/WorkloadChecks.cs) | Untimed CI checks at both population sizes and both system counts |
| [BENCHMARKS.md](BENCHMARKS.md) | Reproduction steps, measurement boundaries and Windows baseline |
| [Registry serializer](src/Divine.Engine/Ecs/EntityRegistrySerializer.cs) | Named component types, versioned JSON, snapshot references, streams and files |
| [Serialization tests](tests/Divine.Engine.Tests/EntityRegistrySerializerTests.cs) | Round trips, reference remapping, rejected inputs, file preservation and batched output |
| [File replacement](src/Divine.Engine/AtomicFile.cs) | Shared write, flush and replacement for configuration and ECS snapshots |
| [Entity queries](src/Divine.Engine/Ecs/EntityQuery.cs) | Reusable filters, ID matching and iteration over the smallest required store |
| [Query tests](tests/Divine.Engine.Tests/EntityQueryTests.cs) | Required and excluded types, membership changes, sparse storage, ID reuse and system integration |
| [ECS systems](src/Divine.Engine/Ecs/SystemGroup.cs) | Optional lifecycle hooks, group membership, dependency ordering and cached execution |
| [System lifecycle tests](tests/Divine.Engine.Tests/SystemLifecycleTests.cs) | Setup, cleanup, restarts, reentry, registry isolation and application failures |
| [Scheduling tests](tests/Divine.Engine.Tests/SystemSchedulingTests.cs) | Tie breaking, cycles, rule changes, registry isolation, failures and query integration |
| [System tests](tests/Divine.Engine.Tests/SystemGroupTests.cs) | Component writes, isolation, slot reuse, membership, reentry and failure recovery |
| [Component store](src/Divine.Engine/Ecs/ComponentStore.cs) | Typed values, paged slot lookup and dense storage |
| [Component tests](tests/Divine.Engine.Tests/ComponentStoreTests.cs) | Copy semantics, invalid IDs, compaction, removal and slot reuse |
| [Entity ID](src/Divine.Engine/Ecs/EntityId.cs) | Immutable runtime identity and value equality |
| [Entity registry](src/Divine.Engine/Ecs/EntityRegistry.cs) | Generation checks, free slots, live count and component ownership |
| [Entity registry tests](tests/Divine.Engine.Tests/EntityRegistryTests.cs) | Registry isolation, invalid IDs, replacement safety and population turnover |
| [Configuration store](src/Divine.Engine/ConfigurationStore.cs) | JSON defaults, validation, diagnostics and explicit saves |
| [Configuration tests](tests/Divine.Engine.Tests/ConfigurationStoreTests.cs) | File preservation, failed writes and round trips |
| [Window configuration](samples/Divine.Window/WindowConfiguration.cs) | Startup settings and frame cap persistence |
| [EngineApplication](src/Divine.Engine/EngineApplication.cs) | Single-use run loop, stop requests and shutdown |
| [Frame clock](src/Divine.Engine/FrameClock.cs) | Presentation timestamps, frame count, delta, FPS and software limits |
| [Frame clock tests](tests/Divine.Engine.Tests/FrameClockTests.cs) | Deterministic timing, reset and pacing checks |
| [Engine logger](src/Divine.Engine/EngineLogger.cs) | Log levels, UTC events and independent output callbacks |
| [Logger tests](tests/Divine.Engine.Tests/EngineLoggerTests.cs) | Filtering, startup, cleanup, failure order and broken outputs |
| [Lifecycle tests](tests/Divine.Engine.Tests/EngineApplicationTests.cs) | Callback ordering, cancellation, reentry and failure handling |
| [Desktop project](src/Divine.Engine.Desktop/Divine.Engine.Desktop.csproj) | OpenTK dependencies and core project reference |
| [WindowApplication](src/Divine.Engine.Desktop/WindowApplication.cs) | Native events, framebuffer presentation and disposal |
| [Perspective camera](src/Divine.Engine/Rendering/PerspectiveCamera.cs) | Right-handed view, vertical field of view and OpenGL projection |
| [Camera tests](tests/Divine.Engine.Tests/PerspectiveCameraTests.cs) | Lens, pose, aspect ratio, shader matrix and depth checks |
| [Camera demo](samples/Divine.Window/CameraDemo.cs) | Orbit and zoom controls, cube, [Lagoon](samples/Divine.Window/Lagoon.png) and [Magma](samples/Divine.Window/Magma.png) surfaces and reference grid |
| [Bounding boxes](src/Divine.Engine/Rendering/BoundingBox.cs) | Headless six-plane test for transformed local bounds |
| [LOD selector](src/Divine.Engine/Rendering/LodSelector.cs) | Projected bounds, visibility, pixel thresholds and hysteresis |
| [Mesh LOD group](src/Divine.Engine.Desktop/Rendering/MeshLodGroup.cs) | Non-owning variant references and shared bounds |
| [Planet descent](samples/Divine.Window/PlanetDescent.cs) | Local terrain patch, sky, clouds and a reversible interior cutaway |
| [Globe demo](samples/Divine.Window/LodDemo.cs) | Three sphere meshes, instance batches and triangle counts |
| [LOD tests](tests/Divine.Engine.Tests/LodTests.cs) | Thresholds, clipping, lens changes, history and variant bounds |
| [Instance data and draw API](src/Divine.Engine.Desktop/Rendering/Mesh.cs) | Shared geometry, separate instance attributes and one indexed draw per batch |
| [Instancing tests](tests/Divine.Engine.Tests/InstancingTests.cs) | Per-copy transforms and data, prefix size, ordinary draws, buffer reuse and cleanup |
| [Tower demo](samples/Divine.Window/CullingDemo.cs) | Draw count comparison with one shared mesh and 441 models |
| [Culling tests](tests/Divine.Engine.Tests/CullingTests.cs) | Clip boundaries, transforms, indexed bounds and draw submission |
| [Shadows](src/Divine.Engine.Desktop/Rendering/ShadowMap.cs) | Caster transforms, depth layers, filtering and cleanup |
| [Shadow tests](tests/Divine.Engine.Tests/ShadowMapTests.cs) | Resource validation, occlusion, all six point-light directions and state restoration |
| [Lights](src/Divine.Engine.Desktop/Rendering/Lighting.cs) | Directional and point lights, shared diffuse GLSL and cached uniforms |
| [Lighting tests](tests/Divine.Engine.Tests/LightingTests.cs) | Light and normal validation, GPU readback, range and replacement |
| [Material](src/Divine.Engine.Desktop/Rendering/Material.cs) | Shared surface color and optional 2D texture |
| [Material tests](tests/Divine.Engine.Tests/MaterialTests.cs) | Channel validation, shader compatibility, binding and resource lifetime |
| [Shader program](src/Divine.Engine.Desktop/Rendering/ShaderProgram.cs) | Vertex, optional geometry and fragment stages, linking, binding, matrices, float and vec3 uniforms, 2D samplers and materials |
| [Mesh](src/Divine.Engine.Desktop/Rendering/Mesh.cs) | Static vertex and index buffers, drawing and disposal |
| [Texture](src/Divine.Engine.Desktop/Rendering/Texture2D.cs) | RGBA8 upload, sampling and disposal |
| [Texture tests](tests/Divine.Engine.Tests/TextureTests.cs) | Input validation, PNG decoding, texture units and pixel readback |
| [Mesh tests](tests/Divine.Engine.Tests/MeshTests.cs) | Geometry validation, context checks and shared buffer lifetime |
| [Graphics test host](tests/Divine.Engine.Tests/GraphicsTestHost.cs) | Runs a window on a test thread with a timeout |
| [Triangle renderer](samples/Divine.Window/TriangleRenderer.cs) | GLSL sources, aspect correction and two meshes sharing an embedded [sunset](samples/Divine.Window/Sunset.png) |
| [Shader tests](tests/Divine.Engine.Tests/ShaderProgramTests.cs) | Headless validation and separate OpenGL failure, recovery and lifetime checks |
| [Input state](src/Divine.Engine/Input/InputState.cs) and [codes](src/Divine.Engine/Input/Key.cs) | Per-update transitions, motion and wheel deltas |
| [Window input](src/Divine.Engine.Desktop/WindowInput.cs) | Native events, focus and cursor capture |
| [Moga White cursors](src/Divine.Engine.Desktop/Cursors/README.md) | Embedded artwork, source credit and distribution caveat |
| [Input tests](tests/Divine.Engine.Tests/InputStateTests.cs) | Headless state and focus checks |
| [Window sample](samples/Divine.Window/Program.cs) | Runnable launcher, frame rate modes and cursor controls |
| [Sample diagnostics](samples/Divine.Window/SampleDiagnostics.cs) | Local session files, standard error, exit code and Windows error dialog |
| [Window smoke check](.github/check_window.py) | Virtual-display integration check |
| [Test project](tests/Divine.Engine.Tests/Divine.Engine.Tests.csproj) | MSTest runner and references to the core and desktop libraries |
| [Assembly tests](tests/Divine.Engine.Tests/EngineAssemblyTests.cs) | Load, target framework, output type and dependency checks |
| [AGENTS.md](AGENTS.md) | Scope, ownership, Git workflow, verification and reporting rules |
| [README.md](README.md) | Project scope and local checkout instructions |
| [ARCHITECTURE.md](ARCHITECTURE.md) | Design decisions and integration contract |
| [ROADMAP.md](ROADMAP.md) | Ordered milestones and future phases |
| [CHANGELOG.md](CHANGELOG.md) | Unreleased history |
| [DEVELOPMENT.md](DEVELOPMENT.md) | Current state and resumption point |
| [CI workflow](.github/workflows/ci.yml) | GitHub Actions triggers, SDK setup and headless checks |
| [Documentation check](.github/check_docs.py) | Required files and local links in root Markdown documents |
| [.gitignore](.gitignore) | Local settings, build output, test artifacts and environment overrides |

## Dependencies and compatibility

The core library targets `net10.0` and sets its initial version to **0.1.0**. No release or compatible game revision exists yet. The SDK policy selects the latest stable .NET 10 feature band from 10.0.100 onward.

The desktop library targets `net10.0` and uses OpenTK.Windowing.Desktop and OpenTK.Graphics 4.9.4. StbImageSharp 2.30.16 decodes trusted images in the desktop library. The sample references both the desktop and physics libraries. From the repository root, run `dotnet run --project samples/Divine.Window --configuration Release` on a desktop with OpenGL 3.3 core support.

The physics library targets `net10.0` and references [BepuPhysics 2.4.0](https://www.nuget.org/packages/BepuPhysics/2.4.0). NuGet also resolved BepuUtilities 2.4.0. The public API exposes no Bepu types. Reference the physics project only where needed.

The test project uses Microsoft.NET.Test.Sdk 18.0.1 with MSTest.TestFramework and MSTest.TestAdapter 4.0.2. These packages stay in the test project. Only the benchmark executable references [BenchmarkDotNet 0.15.8](https://www.nuget.org/packages/BenchmarkDotNet/0.15.8). The following systems are planned.

| Area | Planned technology |
| --- | --- |
| Rendering | OpenTK and OpenGL |
| Debug interface | ImGui.NET |
| Audio | OpenAL |
| Scripting | Roslyn C# scripting |
| Entity storage and queries | Custom ECS |

Verify package versions and API compatibility in the milestone that introduces each engine dependency. The engine must remain buildable without Divine Syntax.

## Continuous integration

CI runs on pushes and pull requests to `main`, and manually from the Actions tab. One Ubuntu job uses read-only repository access. The workflow pins checkout v7.0.1 and setup-dotnet v6.1.0 by commit.

Run `python3 .github/check_docs.py` from the repository root with Python 3.9 or newer. It checks seven required files and relative inline links in root Markdown files. External sites and section anchors are outside its scope.

CI restores [Divine.Engine.slnx](Divine.Engine.slnx), builds Release and runs VSTest without rebuilding. Keep all projects in the solution. Mark GPU-dependent tests with the `GPU` value for `Category` or `TestCategory` and run them separately on suitable hardware. See the [README](README.md) for local commands.

The benchmark step runs `dotnet run --project benchmarks/Divine.Engine.Benchmarks -c Release --no-build -- --verify`. A wrong result fails CI. Run the timed suite separately on an idle machine.

The separate desktop step runs the GPU tests and then the built sample under Xvfb with Mesa software OpenGL. The sample check uses the Ubuntu system Python with python3-xlib and a 24-bit X11 display. It samples the triangle and background before and after a resize, then verifies three gem facets, the sunset on both shapes and the return to the original triangle. The 3D check samples visible cube faces, resizes the window, zooms, orbits, resets and switches back to 2D. It also checks light colors, shadow toggling, colored light inside a shadow, movement, reset, material changes and restoration of the sunset on the triangle. The tower check compares full frames for all four instancing and culling combinations. It repeats the instancing comparison in portrait mode with fewer visible towers. The globe check switches to full detail, verifies all three detail colors while zooming and checks the triangle counts before and after a camera reset. See the [CI workflow](.github/workflows/ci.yml) for the exact commands.

## Verification and limitations

- Phase 6, Milestone 4 passed a Windows .NET 10.0.405 Release build with warnings treated as errors, 279 headless tests, 14 OpenGL tests and ECS workload checks. The Linux [window check](.github/check_window.py) now checks playback and reset.
- [Orbits](ARCHITECTURE.md#orbits) use caller-supplied periods for fixed ellipses with no perturbations. F10 starts paused and samples the planet and moon at the same time. The existing views and controls remain available.

- Phase 6, Milestone 3 passed a Windows .NET 10.0.405 Release build with warnings treated as errors, 273 headless tests, 14 OpenGL tests and ECS workload checks. The RTX 2050 rendered all three F10 views at 1344 × 768. Translating every position by 10¹⁵ m per axis preserved the scene pixels outside the overlay. The [window check](.github/check_window.py) exercises translation, horizon, eclipse, zoom and reset.
- [Astronomical rendering](ARCHITECTURE.md#astronomical-rendering) draws opaque spheres in a separate background pass. Local geometry draws in front. F10 uses procedural surface shading. F9 remains the separate terrain flight.

- Phase 6, Milestone 2 passed a Windows .NET 10.0.405 Release build with warnings treated as errors, 268 headless tests, 13 OpenGL tests and ECS workload checks. A stationary F6 recenter at the distant site changed each sampled colour channel by at most 1 out of 255 in the central 640 × 320 region on the RTX 2050. The [window check](.github/check_window.py) exercises manual and automatic shifts.
- The [floating origin](ARCHITECTURE.md#floating-origin) tracks a caller-supplied focus. F6 uses a 128 m threshold. Rigid-body shifts are explicit between simulation steps and wake bodies. Keep authoritative positions in doubles and rebuild local data across distant teleports.

- Phase 6, Milestone 1 passed a Windows .NET 10.0.405 Release build with warnings treated as errors, 258 headless tests, 13 OpenGL tests and ECS workload checks. The precision demo rendered terrain and exited cleanly. The [window check](.github/check_window.py) compares terrain at both sites and checks movement and reset.
- [Double precision](ARCHITECTURE.md#double-precision) preserves small offsets when the caller supplies a nearby reference. The F6 comparison translates the same grid along X. Physics and graphics remain single precision.

- Phase 5, Milestone 8 passed a Windows .NET 10.0.405 Release build with warnings treated as errors, 250 headless tests, 13 OpenGL tests and ECS workload checks. The Windows flight rendered and exited cleanly. At 1344 × 768 the default route submitted 884,736 terrain and water triangles in orbit and 179,712 at the coast. The [window check](.github/check_window.py) exercises travel, daylight, sunset, reversal and reset.
- [Flight](ARCHITECTURE.md#space-to-surface-transitions) keeps 96 full-resolution patches resident and steers a camera on a small planet. Clearance follows the finest terrain triangles and a conservative wave envelope. It does not provide collision response or planet-scale streaming.
- Phase 5, Milestone 7.1 passed a Windows .NET 10.0.405 Release build with warnings treated as errors, 244 headless tests, 13 OpenGL tests and ECS workload checks. The new [position-based water](ARCHITECTURE.md#position-based-water) replaces the F8 close-up solver. The existing SPH API and planet view remain available. No migration or package changes are required.
- The [combined benchmark](README.md#local-water-physics) on the i5-13420H and RTX 2050 measured 8.04 ms mean, 7.22 ms median and 12.35 ms p95 at 1280 × 720. It used the same 60 warm-up frames, 300 measured frames, three drops and 1,000 fixed steps as Milestone 7, with up to 1,316 fluid particles and 384 spray tracers. It includes a GPU finish and excludes swaps. Timing varies with machine load.
- In a matched test with 100 settling steps and a 320 kg, 0.65 m radius sphere released from rest at Y = 2 m, the new ball cleared the floor by 0.45 m. During seconds four to five its peak vertical speed was 0.094 m/s. The solver uses one sphere and a bounded volume. Refinement persists until reset. Spray carries no fluid mass.
- Phase 5, Milestone 7 passed a Windows .NET 10.0.405 Release build with warnings treated as errors, 237 headless tests, 13 OpenGL tests and ECS workload checks. Both water startup modes rendered and exited cleanly. The [window check](.github/check_window.py) covers sea level, wave motion, local water, particles and stepping.
- The original Milestone 7 benchmark averaged 4.87 ms per frame (4.11 ms median, 8.14 ms p95) at 1280 × 720 on the i5-13420H and NVIDIA GeForce RTX 2050 laptop. After 60 warm-up frames, 300 measured frames included three drops, 1,000 fixed steps for 980 particles, surface reconstruction, ocean rendering and a GPU finish per frame. Timing excludes display swaps and uses the local ocean view.
- Phase 5, Milestone 6 passed a Windows .NET 10.0.405 Release build with warnings treated as errors, 231 headless tests, 13 OpenGL tests and ECS workload checks. The eight new cases include a framebuffer comparison against the headless sunlight calculation.
- The [F7 atmosphere](README.md#planetary-atmospheres) restored the original 1280 × 720 frame after reset. The [window check](.github/check_window.py) exercises the air toggle, blue daylight, sunset and night from the horizon. The [atmosphere model](ARCHITECTURE.md#planetary-atmospheres) uses single scattering, a spherical planet shadow and three fixed sun directions in the sample. Clouds and weather remain outside this milestone.

- Phase 5, Milestone 5 passed a Windows .NET 10.0.405 Release build with warnings treated as errors, 224 headless tests, 12 OpenGL tests and ECS workload checks. Run the seven new cases with `dotnet test tests/Divine.Engine.Tests -c Release --filter FullyQualifiedName~SphericalTerrainTests`.
- The [F7 viewer](README.md#explore-spherical-terrain) submitted 190,368 of 442,368 triangles at 1280 × 720. Reset restored the opening frame exactly. Nine F6 frames matched the prior implementation. The [window check](.github/check_window.py) covers face colors, detail, grid, seed, relief, zoom and reset. The viewer builds all [spherical patches](ARCHITECTURE.md#spherical-surfaces) synchronously and retains three levels per patch.

- Phase 5, Milestone 4 passed a Windows .NET 10.0.405 Release build with warnings treated as errors, 217 headless tests, 12 OpenGL tests and ECS workload checks. Run the nine new cases with `dotnet test tests/Divine.Engine.Tests -c Release --filter FullyQualifiedName~TerrainLodTests`.
- At 1280 × 720 the initial F6 view submitted 124,224 triangles for 30 visible chunks, compared with 245,760 at full detail. Reset and switching back from full detail reproduced the initial frame exactly. The [window check](.github/check_window.py) exercises colors, triangle counts, zoom and reset. The [three cached levels](ARCHITECTURE.md#terrain-level-of-detail) cost additional GPU memory and switch without blending. Generation remains synchronous.

- Phase 5, Milestone 3 passed a Windows .NET 10.0.405 Release build with warnings treated as errors, 208 headless tests, 12 OpenGL tests and ECS workload checks. The new cases cover geometry, edge normals at large signed coordinates, 32-bit indices, validation and a framebuffer readback.
- The [terrain viewer](README.md#view-terrain-meshes) launched on Windows. Reset reproduced the initial 1280 × 720 frame after toggling both overlays and moving right. The [window check](.github/check_window.py) exercises F6, shading, overlays, movement and reset. Milestone 3 introduced [fixed-resolution meshes](ARCHITECTURE.md#terrain-meshes) without collision geometry.

- Phase 5, Milestone 2 passed a Windows .NET 10.0.405 Release build with warnings treated as errors, 199 headless tests, 11 OpenGL tests and ECS workload checks. Run the ten new cases with `dotnet test tests/Divine.Engine.Tests -c Release --filter FullyQualifiedName~TerrainChunkTests`.
- The [chunk preview](README.md#explore-terrain-chunks) launched on Windows. Moving right kept 18 of 21 chunks. Reset restored the original frame exactly. Five F4 frames matched the prior implementation. The [window check](.github/check_window.py) covers movement, markers, grid visibility, grayscale and reset. [Chunk generation](ARCHITECTURE.md#terrain-chunks) is synchronous and the preview is a 2D height map.

- Phase 5, Milestone 1 passed a Windows .NET 10.0.405 Release build with warnings treated as errors, 189 headless tests, 11 OpenGL tests and ECS workload checks. Run the eight new tests with `dotnet test tests/Divine.Engine.Tests -c Release --filter FullyQualifiedName~TerrainNoiseTests`.
- The [noise preview](README.md#preview-terrain-noise) launched on Windows. Restoring the original settings reproduced the 1280 × 720 frame exactly. The [window check](.github/check_window.py) exercises seed changes, grayscale, octave changes and reset. The preview is a 2D field. See [sampling limits](ARCHITECTURE.md#terrain-noise).

- Phase 4, Milestone 8 passed a Windows .NET 10.0.405 Release build with warnings treated as errors, 181 headless tests, 11 OpenGL tests and ECS workload checks. Run the six new checks with `dotnet test tests/Divine.Engine.Tests -c Release --filter FullyQualifiedName~PhysicsDebugTests`.
- The [physics viewer](ARCHITECTURE.md#physics-debugging) rendered at 1280 × 720 on Windows. The [window check](.github/check_window.py) exercises F3, pause, reset, single stepping, overlay toggles and orbit. Joint lines connect centers. Contact normals use the previous step's collision data.

- Phase 4, Milestone 7 passed a Windows .NET 10.0.405 Release build with warnings treated as errors, 175 headless tests, 11 OpenGL tests and ECS workload checks. The [gravity example](README.md#apply-gravity) printed `1.75` and `0.50`. Run the eight new cases with `dotnet test tests/Divine.Engine.Tests -c Release --filter FullyQualifiedName~GravityTests`.
- [Gravity](ARCHITECTURE.md#gravity) is uniform within each world and affects dynamic bodies only. A change wakes sleeping groups and takes effect on the next step. The desktop sample is unchanged.

- Phase 4, Milestone 6 passed a Windows .NET 10.0.405 Release build with warnings treated as errors, 167 headless tests, 11 OpenGL tests and ECS workload checks. The [README example](README.md#connect-rigid-bodies) printed `2`. Run the ten new tests with `dotnet test tests/Divine.Engine.Tests -c Release --filter FullyQualifiedName~PhysicsConstraintTests`.
- [Physics constraints](ARCHITECTURE.md#physics-constraints) use fixed solver settings and correct errors over time. Connected bodies retain collision response. The desktop sample is unchanged.

- Phase 4, Milestone 5 passed a Windows .NET 10.0.405 Release build with warnings treated as errors, 157 headless tests, 11 OpenGL tests and ECS workload checks. The [README example](README.md#cast-physics-rays) printed `2` and `6`. Run the ten new tests with `dotnet test tests/Divine.Engine.Tests -c Release --filter FullyQualifiedName~RaycastTests`.
- [Raycasts](ARCHITECTURE.md#raycasts) query shaped bodies on the simulation thread. A hit at the origin has no surface normal. Queries accept one optional body to ignore. The desktop sample is unchanged.

- Phase 4, Milestone 4 passed a Windows .NET 10.0.405 Release build with warnings treated as errors, 147 headless tests, 11 OpenGL tests and ECS workload checks. The [README example](README.md#read-physics-contacts) printed `Began`, `Persisted` and `Ended`. Run the ten new tests with `dotnet test tests/Divine.Engine.Tests -c Release --filter FullyQualifiedName~PhysicsContactTests`.
- [Contact reporting](ARCHITECTURE.md#physics-contacts) uses a minimum detection margin of 0.00001 world units. The lists cover the last successful step, exclude separated points and expose geometry sampled before resolution. Copy results to keep them across steps. The desktop sample is unchanged.

- Phase 4, Milestone 3 passed a Windows .NET 10.0.405 Release build with warnings treated as errors, 137 headless tests, 11 OpenGL tests and ECS workload checks. The [README example](README.md#use-collision-shapes) measured a minimum ball center height of 0.4976 for a radius of 0.5. Run the eight new tests with `dotnet test tests/Divine.Engine.Tests -c Release --filter FullyQualifiedName~CollisionShapeTests`.
- Each body accepts one [collision shape](ARCHITECTURE.md#collision-shapes) at creation. The physics tests use the public API exclusively.

- Phase 4, Milestone 2 passed a Windows .NET 10.0.405 Release build with warnings treated as errors, 129 headless tests, 11 OpenGL tests and ECS workload checks. The [rigid body example](README.md#move-rigid-bodies) printed `4`. Run the eight new tests with `dotnet test tests/Divine.Engine.Tests -c Release --filter FullyQualifiedName~RigidBodyTests`.
- [Shapeless dynamic bodies](ARCHITECTURE.md#rigid-bodies) use one moment of inertia for all three axes.

- Phase 4, Milestone 1 passed a Windows .NET 10.0.405 Release build with warnings treated as errors, 121 headless tests, 11 OpenGL tests and the ECS workload checks. The [README example](README.md#run-headless-physics) printed `100`. Run the six new checks with `dotnet test tests/Divine.Engine.Tests -c Release --filter FullyQualifiedName~PhysicsWorldTests`.
- Each [physics world](ARCHITECTURE.md#physics-world) runs on one owning thread. The integration tests verify motion and collision response.

- Phase 3, Milestone 8 passed a Windows .NET 10.0.405 Release build with warnings treated as errors, 115 headless tests, 11 OpenGL tests and the benchmark workload checks. All 24 timed cases finished. The [Windows baseline](BENCHMARKS.md) records medians, managed allocations and short iteration warnings. Repeat measurements on the same machine before judging performance changes.

- Phase 3, Milestone 7 passed a Windows .NET 10.0.405 Release build with warnings treated as errors, 115 headless tests and 11 OpenGL tests. The README example printed `Planet`. Run the eight new tests with `dotnet test Divine.Engine.slnx -c Release --filter FullyQualifiedName~EntityRegistrySerializerTests`.
- [ECS snapshots](ARCHITECTURE.md#ecs-snapshots) use System.Text.Json and explicit component names. Loads parse the full document and build a fresh registry. Recreate runtime systems and queries after loading. The version 1 reader rejects unknown formats. The 10,000-entity write test checks batching and correctness, without timing the operation.

- Phase 3, Milestone 6 passed a Windows .NET 10.0.405 Release build with warnings treated as errors, 107 headless tests and 11 OpenGL tests. Run the eight new checks with `dotnet test Divine.Engine.slnx -c Release --filter FullyQualifiedName~SystemLifecycleTests`.
- The [ECS system lifecycle](ARCHITECTURE.md#ecs-system-lifecycle) fixes the schedule from initialization through shutdown. The host must shut down an initialized group. A failed initialization triggers cleanup automatically. Restarting keeps the registry and its data.

- Phase 3, Milestone 5 passed a Windows .NET 10.0.405 Release build with warnings treated as errors, 99 headless tests and 11 OpenGL tests. Run the seven new checks with `dotnet test Divine.Engine.slnx -c Release --filter FullyQualifiedName~SystemSchedulingTests`.
- [Scheduling](ARCHITECTURE.md#system-scheduling) orders registered instances on one owning thread. Change rules outside callbacks and active lifetimes. Each new rule is checked for cycles immediately. The host still supplies the simulation interval and decides when to update.

- Phase 3, Milestone 4 passed a Windows .NET 10.0.405 Release build with warnings treated as errors, 92 headless tests and 11 OpenGL tests. Run the seven new checks with `dotnet test Divine.Engine.slnx -c Release --filter FullyQualifiedName~EntityQueryTests`. The 100,000-entity case verifies filtering, destruction and repopulation after compaction. It does not measure performance.
- [Entity queries](ARCHITECTURE.md#entity-queries) require at least one component type. Match order is unspecified. Replacing values is safe while iterating. Copy the IDs with `ToArray()` before adding or removing filtered components or destroying matches.

- Phase 3, Milestone 3 passed a Windows .NET 10.0.405 Release build with zero warnings and errors, 85 headless tests and 11 OpenGL tests. Run the six new checks with `dotnet test Divine.Engine.slnx -c Release --filter FullyQualifiedName~SystemGroupTests`.
- [ECS systems](ARCHITECTURE.md#ecs-systems) run synchronously. The host chooses the interval. Systems can use supplied IDs or query the registry. If a system fails, prior writes remain visible and later systems skip that pass.

- [Phase 3, Milestone 2 CI](https://github.com/f1ldas-server/divine-engine/actions/runs/51957058466) built .NET 10 Release with zero warnings and errors. All 79 headless tests, 11 software OpenGL tests and the Xvfb desktop check passed. Six new tests cover [component storage](ARCHITECTURE.md#component-storage). One attaches positions to 100,000 entities, replaces half the population and checks every position afterward. This measures correctness only. Native Windows hardware remains untested.
- [Phase 3, Milestone 1 CI](https://github.com/f1ldas-server/divine-engine/actions/runs/51956064953) built .NET 10 Release with zero warnings and errors. All 73 headless and 11 software OpenGL tests and the Xvfb desktop check passed. Six new tests cover [entity identity](ARCHITECTURE.md#entity-identity). One test creates 100,000 IDs, releases half, reuses all 50,000 freed slots and checks every original ID. This is a correctness test. Native Windows hardware remains untested.
- Use one owning thread per registry. IDs last only for the running registry. Components are non-nullable value types. Reads return shallow copies. Destroying an entity visits all registered stores. Snapshot row numbers do not provide persistent identities across saves.
- [Globe descent CI](https://github.com/f1ldas-server/divine-engine/actions/runs/51955209422) built .NET 10 Release with zero warnings and errors. All 67 headless and 11 software OpenGL tests passed. Xvfb checked clouds, a surface horizon, the cutaway, automatic travel toward the core and the return to orbit. The sample uses existing mesh and shader APIs with no dependency or game changes. The procedural patch is local and the cutaway is illustrative. Native Windows performance remains untested.
- [Phase 2, Milestone 10 CI](https://github.com/f1ldas-server/divine-engine/actions/runs/51953614166) built .NET 10 Release with zero warnings and errors. All 67 headless and 11 software OpenGL tests passed. Xvfb verified 37,632 triangles compared with 848,256 at full detail in the starting view, and 24,416 triangles from far away. Native Windows hardware and FPS impact remain untested.
- [Mesh level of detail](ARCHITECTURE.md#mesh-level-of-detail) switches between supplied variants without blending. The globe is a rendering example. Planetary terrain streaming, simulation detail and shadow level selection are outside this milestone. No new dependencies or game changes.
- [Phase 2, Milestone 9 CI](https://github.com/f1ldas-server/divine-engine/actions/runs/51952439155) built .NET 10 Release with zero warnings and errors. All 62 headless and ten software OpenGL tests passed. Xvfb verified identical images when switching to one tower draw from 156 draws with culling, 441 without culling and 83 in portrait. Native Windows hardware and FPS gains remain untested.
- [Instancing](ARCHITECTURE.md#instancing) streams the submitted records per batch. Callers must group copies by mesh and compatible render state. Shadow casters continue to draw individually. No dependency or game changes.
- [Phase 2, Milestone 8 CI](https://github.com/f1ldas-server/divine-engine/actions/runs/51950990214) built .NET 10 Release with zero warnings and errors. All 62 headless and nine software OpenGL tests passed. Xvfb verified identical pixels at 1344 × 768 with 156 of 441 tower draws, then 83 draws at 576 × 768. These counts measure submissions only. Native Windows hardware remains untested.
- [Frustum culling](ARCHITECTURE.md#frustum-culling) uses static indexed bounds. It can keep occluded objects and requires expanded bounds for vertex displacement. No dependency or game changes.
- [Phase 2, Milestone 7 CI](https://github.com/f1ldas-server/divine-engine/actions/runs/51949855259) built .NET 10 Release with zero warnings and errors. All 58 headless and eight software OpenGL tests passed. Xvfb verified shadow toggling, colored light inside the sun shadow, movement and reset. Native Windows hardware remains untested for this milestone.
- [Shadows](ARCHITECTURE.md#shadows) use one bounded directional map and six depth layers per point light. Only opaque mesh casters are supported. The demo uses 512 × 512 layers and reserves texture unit 1 for shadows. No new dependencies, core library changes or game changes.

- [Phase 2, Milestone 6 CI](https://github.com/f1ldas-server/divine-engine/actions/runs/51948732695) built .NET 10 Release with zero warnings and errors. All 57 headless and seven software OpenGL tests passed. Xvfb verified colored illumination on the cube and grid, lamp motion, reset and restoration of the unlit view. Native Windows hardware remains untested for this milestone.
- [Lights](ARCHITECTURE.md#lights) support ambient RGB, one sun and up to four local lights per draw. Adding normals increased vertex stride from 32 to 44 bytes. Rebuild consumers and update any custom code that assumes the older layout. No new dependencies, core library changes or game changes.

- [Phase 2, Milestone 5 CI](https://github.com/f1ldas-server/divine-engine/actions/runs/51938407254) built .NET 10 Release with zero warnings and errors. All 54 headless and six software OpenGL tests passed. Xvfb verified all three cube presets, solid tints and restoration of the 2D sunset. Native Windows hardware remains untested for this milestone.
- [Materials](ARCHITECTURE.md#materials) support one optional color map on unit zero. The caller owns the texture. No new dependencies, core library changes or game changes.

- [Phase 2, Milestone 4 CI](https://github.com/f1ldas-server/divine-engine/actions/runs/51937459568) built .NET 10 Release with zero warnings and errors. All 52 headless and five software OpenGL tests passed. Xvfb verified visible cube faces, portrait and landscape proportions, zoom, keyboard orbit, reset and the return to 2D. Native Windows hardware and mouse drag still need manual verification.
- The [camera](ARCHITECTURE.md#perspective-camera) uses single-precision positions and finite clip planes. The demo limits pitch to stay above the grid. No new dependencies or game changes.

- [Phase 2, Milestone 3 CI](https://github.com/f1ldas-server/divine-engine/actions/runs/51936279579) built .NET 10 Release with zero warnings and errors. All 47 headless and four software OpenGL tests passed. Xvfb verified the sunset orientation on each mesh and the return to vertex colors. Native Windows hardware remains untested for this milestone.
- The texture milestone increased vertex stride from 24 to 32 bytes. Rebuild consumers and update any code that assumes the old memory layout.
- [Textures](ARCHITECTURE.md#textures) are static, clamp at the edges and have a single level. Loading is synchronous. PNG decoding and alpha preservation are covered by tests. The core library and game are unchanged.

- [Phase 2, Milestone 2 CI](https://github.com/f1ldas-server/divine-engine/actions/runs/51934752351) built .NET 10 Release with zero warnings and errors. All 44 headless and three software OpenGL tests passed. Xvfb verified three gem facets and switching back to the original triangle. This milestone still needs a native Windows hardware check.
- Phase 2, Milestone 1 passed a Windows .NET 10.0.405 Release build with zero warnings and errors, 41 headless tests and two OpenGL tests. A local framebuffer check using the sample renderer on the RTX 2050 read RGB (119, 132, 245) at the centroid and (10, 18, 32) outside the triangle at 1280 × 720 and 480 × 720.
- [Meshes](ARCHITECTURE.md#indexed-meshes) support static indexed triangles with positions and colors. The caller binds the shader. No new packages or game changes.

- [Milestone 7 CI](https://github.com/f1ldas-server/divine-engine/actions/runs/51922485704) built Release with zero warnings and errors. All 39 headless tests passed. Xvfb verified that the F2 cap survives a restart and invalid settings remain untouched. Unavailable storage did not prevent clean exit. Native Windows behavior remains unverified.
- [Milestone 6 CI](https://github.com/f1ldas-server/divine-engine/actions/runs/51835328607) built Release with zero warnings and zero errors. All 29 headless tests passed. Xvfb verified session files, normal shutdown, input, cursor animation and frame timing. Unsupported OpenGL and missing display checks verified stack traces, standard error and exit code 1. A blocked log path still allowed normal window operation.
- The [desktop host](ARCHITECTURE.md#desktop-window) assumes sole ownership of the GLFW error callback. The Windows dialog needs a manual check on Windows. The sample keeps log files until manually removed.
- Software caps are upper bounds. The virtual display cannot verify physical VSync or laptop performance. See [frame timing](ARCHITECTURE.md#frame-timing) for the reset and sampling rules.
- The engine uses physical key positions and client-area 32 × 32 cursors. High-DPI behavior remains unverified. Confirm the [artwork terms](src/Divine.Engine.Desktop/Cursors/README.md) before public distribution.

### Resume on Windows

If using a downloaded ZIP, extract the updated archive into a fresh folder and run the [sample](README.md#open-the-sample-window) from the directory containing Divine.Engine.slnx.

The flight branch starts at `8171377` on `main`, the merge of [local water physics](https://github.com/f1ldas-server/divine-engine/pull/41). The Windows checkout matched GitHub before Milestone 8 began.

Before resuming, check `git status --short --branch` and `git remote -v`. Confirm that `origin` points to `https://github.com/f1ldas-server/divine-engine.git`. Fetch with `git fetch origin` and inspect `git log --oneline --left-right HEAD...origin/main`.

On a clean `main` with no local-only commits, run `git merge --ff-only origin/main`. Preserve any local work and investigate divergence before proceeding. Confirm that `git rev-parse HEAD origin/main` prints identical IDs, then run `git fsck --full --strict` and the documentation check above.

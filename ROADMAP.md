# Divine Engine roadmap

## Phase 0 - Repository infrastructure

| Milestone | Work | Status |
| --- | --- | --- |
| 1 | Verify GitHub identity and access | Verified |
| 2 | Create private engine and game repositories | Verified |
| 3 | Configure adjacent checkouts on main | Initialized locally while empty |
| 4 | Establish the documentation and Git ignore rules | Complete |
| 5 | Write persistent development instructions in [AGENTS.md](AGENTS.md) | Complete |
| 6 | Configure basic continuous integration | Complete |
| 7 | Verify the initial project structure, commits and remote synchronization | Verified on GitHub, in the cloud and on Windows |

Complete one approved milestone at a time. Stop for approval before moving on.

## Phase 1 - Engine foundation

| Milestone | Work | Status |
| --- | --- | --- |
| 1 | .NET 10 solution, class library and headless tests | Complete |
| 2 | Application lifecycle | Complete |
| 3 | Window creation | Complete |
| 4 | Input management | Complete |
| 5 | Frame timing | Complete |
| 6 | Logging and error handling | Complete |
| 7 | Configuration management | Complete |

## Phase 2 - Rendering

| Milestone | Work | Status |
| --- | --- | --- |
| 1 | Shader programs | Complete |
| 2 | Meshes | Complete |
| 3 | Textures | Complete |
| 4 | Perspective camera | Complete |
| 5 | Materials | Complete |
| 6 | Lights | Complete |
| 7 | Shadows | Complete |
| 8 | Culling | Complete |
| 9 | Instancing | Complete |
| 10 | Level of detail | Complete |

## Phase 3 - Entity component system

| Milestone | Work | Status |
| --- | --- | --- |
| 1 | Entity IDs | Complete |
| 2 | Component storage | Complete |
| 3 | Systems | Complete |
| 4 | Queries | Complete |
| 5 | Scheduling | Complete |
| 6 | Lifecycle | Complete |
| 7 | Serialization | Complete |
| 8 | [Benchmarks](BENCHMARKS.md) | Complete |

## Phase 4 - Physics

| Milestone | Work | Status |
| --- | --- | --- |
| 1 | [BepuPhysics v2 integration](ARCHITECTURE.md#physics-world) | Complete |
| 2 | [Rigid bodies](README.md#move-rigid-bodies) | Complete |
| 3 | [Collision shapes](README.md#use-collision-shapes) | Complete |
| 4 | [Contacts](README.md#read-physics-contacts) | Complete |
| 5 | [Raycasts](README.md#cast-physics-rays) | Complete |
| 6 | [Constraints](README.md#connect-rigid-bodies) | Complete |
| 7 | [Gravity](README.md#apply-gravity) | Complete |
| 8 | [Physics debugging](README.md#inspect-physics) | Complete |

## Phase 5 - Terrain and planets

| Milestone | Work | Status |
| --- | --- | --- |
| 1 | [Noise](README.md#preview-terrain-noise) | Complete |
| 2 | [Chunks](README.md#explore-terrain-chunks) | Complete |
| 3 | [Terrain meshes](README.md#view-terrain-meshes) | Complete |
| 4 | [Terrain level of detail](README.md#terrain-level-of-detail) | Complete |
| 5 | [Spherical surfaces](README.md#explore-spherical-terrain) | Complete |
| 6 | [Atmospheres](README.md#planetary-atmospheres) | Complete |
| 7 | [Water](README.md#water) | Complete |
| 7.1 | [Local water physics](README.md#local-water-physics) | Complete |
| 8 | [Space-to-surface transitions](README.md#fly-from-space-to-the-surface) | Complete |

## Phase 6 - Astronomical systems

| Milestone | Work | Status |
| --- | --- | --- |
| 1 | [Double precision](README.md#double-precision) | Complete |
| 2 | [Floating origin](README.md#floating-origin) | Complete |
| 3 | [Astronomical rendering](README.md#astronomical-rendering) | Complete |
| 4 | [Orbits](README.md#orbits) | Complete |
| 5 | Coordinate frames | Awaiting approval |

## Engine phases

| Phase | Goal | Scope |
| --- | --- | --- |
| 1 | Foundation | Begin with the solution and projects. Then add lifecycle, window, input, timing, logging, errors and configuration. |
| 2 | Rendering | Shaders, meshes, textures, perspective camera, materials, lights, shadows, culling, instancing and level of detail. |
| 3 | Entity component system | Entity IDs, component storage, systems, queries, scheduling, lifecycle, serialization and benchmarks. |
| 4 | Physics | BepuPhysics v2, rigid bodies, shapes, contacts, raycasts, constraints, gravity and debugging. |
| 5 | Terrain and planets | Noise, chunks, terrain meshes and detail levels, spherical surfaces, atmospheres, water and transitions. |
| 6 | Astronomical systems | Double precision, floating origin, astronomical rendering, orbits, coordinate frames, partitioning and simulation detail. |
| 7 | Simulation | Independent clock, fixed steps, time scaling, jobs, background work, detail levels, seeded randomness, events and persistence. |
| 8 | Development tools | Inspector, hierarchy, object creation, console, profiler, memory, simulation controls and world inspection. |
| 9 | Scripting | Roslyn, controlled API, custom components and systems, error handling, mod loading and examples. |
| 10 | Validation | CPU and GPU profiling, memory, threading, entity benchmarks, long runs, save validation and stability. |

# Divine Engine roadmap

## Phase 0 - Repository infrastructure

| Milestone | Work | Status |
| --- | --- | --- |
| 1 | Verify GitHub identity and access | Verified |
| 2 | Create private engine and game repositories | Verified |
| 3 | Configure adjacent checkouts on main | Initialized locally while empty |
| 4 | Establish documentation and Git ignore rules | Complete |
| 5 | Write contributor instructions | Complete |
| 6 | Configure continuous integration | Complete |
| 7 | Verify project structure and remote synchronization | Verified on GitHub and in cloud; Windows sync pending |

Complete one approved milestone at a time.

## Phase 1 - Engine foundation

| Milestone | Work | Status |
| --- | --- | --- |
| 1 | .NET 10 solution, class library and headless tests | Complete |
| 2 | Application lifecycle | Complete |
| 3 | Window creation | Complete |
| 4 | Input management | Complete |
| 5 | Frame timing | Complete |
| 6 | Logging and error handling | Complete |
| 7 | Configuration management | In progress |

## Engine phases

| Phase | Goal | Scope |
| --- | --- | --- |
| 1 | Foundation | Solution, lifecycle, window, input, timing, logging, errors and configuration. |
| 2 | Rendering | Shaders, meshes, textures, camera, materials, lights, shadows, culling, instancing and LOD. |
| 3 | Entity component system | Entity IDs, component storage, systems, queries, scheduling, serialization and benchmarks. |
| 4 | Physics | BepuPhysics v2, rigid bodies, shapes, contacts, raycasts, constraints, gravity and debugging. |
| 5 | Terrain and planets | Noise, chunks, spherical surfaces, atmospheres, water and transitions. |
| 6 | Astronomical systems | Double precision, floating origin, orbits, coordinate frames and simulation detail. |
| 7 | Simulation | Independent clock, fixed steps, time scaling, jobs, detail levels, seeded randomness, events and persistence. |
| 8 | Development tools | Inspector, hierarchy, console, profiler, simulation controls and world inspection. |
| 9 | Scripting | Roslyn, controlled API, custom components, error handling and mod loading. |
| 10 | Validation | CPU/GPU profiling, memory, threading, benchmarks, long runs and stability. |

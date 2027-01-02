# Divine Engine architecture

## Ownership

Divine Engine will provide reusable rendering, physics, input, audio, assets, simulation infrastructure, procedural generation, scripting and development tools. The dependency direction is **Divine Syntax → Divine Engine**. The engine must build and run its own tests without a game checkout.

## Project boundary

[Divine.Engine.slnx](Divine.Engine.slnx) groups the core, desktop and physics libraries under `src`, the window launcher under `samples`, tests under `tests` and performance measurements under `benchmarks`. The SDK builds `Divine.Engine.dll` with the version defined in its project file. The core library has no package dependencies. The test project references all three libraries and owns the test packages. Only tests marked `GPU` require a display.

## Application lifecycle

[EngineApplication](src/Divine.Engine/EngineApplication.cs) runs on the thread that calls `Run`. Use a fresh instance per lifetime. An atomic guard rejects repeated, concurrent or recursive calls before they can start a second loop.

1. If a stop or token cancellation is already visible at startup, return without callbacks. The run is still consumed.
2. Call `OnInitialize` once. The application owns the resources it acquires.
3. Check the stop flag and cancellation token before each `OnUpdate`. Any thread may call `RequestStop` repeatedly. The active callback must return before shutdown can begin.
4. Once initialization starts, always invoke `OnShutdown` exactly once on the same thread. Cleanup must tolerate partial initialization. A single failure propagates to the caller. If cleanup also fails, an `AggregateException` carries the original failure first and the cleanup error second.

The core loop leaves pacing to the application. A callback that never returns will delay shutdown indefinitely. An update does not imply a rendered frame or a fixed interval of simulation time.

## Logging and failures

Set `EngineApplication.Logger` before calling `Run` to opt in. [EngineLogger](src/Divine.Engine/EngineLogger.cs) delivers UTC timestamps, severity, a message and the original exception to each output on the calling thread. The default threshold is Information. Output callbacks own their resources and should return promptly. The logger isolates exceptions from each output so another output can still receive the event. Hosts sharing a logger across threads must synchronize their own output resources.

The lifecycle reports initialization, successful startup and clean exit. It records errors at the failing stage before propagating them. A failed shutdown gets its own entry even when an earlier callback failed. A run skipped before initialization stays silent. The loop emits no per-frame messages.

The [sample host](samples/Divine.Window/SampleDiagnostics.cs) owns the file path, standard error, Windows error dialog and exit code. It catches managed failures at its process boundary. Native process termination and forced shutdown may leave only a partial log.

## Configuration

[ConfigurationStore<T>](src/Divine.Engine/ConfigurationStore.cs) reads small JSON files on demand. The host supplies a path, a factory for fresh defaults and an optional validator returning an error message or null. The default serializer uses case-sensitive camelCase and rejects unknown and duplicate keys. Callers may supply their own serializer options.

`Load` never writes. Missing files produce `CreatedDefaults`, invalid JSON, null or rejected settings produce `InvalidDefaults` with a diagnostic, and valid settings produce `Loaded`. Other I/O errors propagate. Explicit `Save` validates before writing, flushes a temporary file beside the destination, then replaces it using the filesystem's rename semantics. Hosts should coordinate concurrent edits.

The [sample](samples/Divine.Window/WindowConfiguration.cs) owns the schema, path and recovery policy. It skips saving after invalid or unreadable input and logs storage failures as warnings. See [sample settings](README.md#configure-the-sample).

## Desktop window

[Divine.Engine.Desktop](src/Divine.Engine.Desktop/Divine.Engine.Desktop.csproj) depends on the core library and owns the OpenTK references. The [launcher](samples/Divine.Window/Program.cs) calls `WindowApplication.Run` on the process main thread. The engine lifecycle owns the loop. OpenTK supplies a native window and a current OpenGL 3.3 core context.

The desktop host assumes sole ownership of GLFW's process-wide error callback. It installs a static callback that records the first error on the calling thread without throwing through native code. On the window thread, the host checks for pending errors after GLFW initialization, window setup, event processing, frame presentation and cleanup. An exception raised directly by OpenTK takes precedence. The callback keeps no application reference and remains installed after shutdown.

Each update processes native events. A close request stops the loop before another swap. Minimized windows and empty framebuffers suspend presentation and wait for events for at most 100 ms at a time so cancellation can still be observed. When the drawable size changes, the viewport follows framebuffer pixels, which can differ from logical window dimensions on scaled displays.

The desktop layer clears the color buffer before each swap. Shutdown disposes the native window and its context on the owning thread.

## Shader programs

The desktop host raises `GraphicsInitialized` once the context is ready. It raises `Rendering` between the clear and swap on each drawable frame. Applications without a renderer keep the original navy clear. Once graphics initialization starts, `GraphicsShutdown` runs even if a callback fails. The window releases input and destroys its context after that callback.

[ShaderProgram](src/Divine.Engine.Desktop/Rendering/ShaderProgram.cs) belongs to its creating window. Compilation checks each stage separately. Linking checks the combined program. Both paths include driver logs on failure. Temporary shaders are marked for deletion as soon as they are attached. A successful link detaches them and a failed build deletes the program.

`Use` binds a program. `SetFloat` binds it and writes an active scalar float using the location cached at link time. Missing, optimized-out, array and incompatible uniforms are rejected. The caller owns disposal. Disposing the current program unbinds it first. Applications must release programs while the creating context is current on the window thread.

## Indexed meshes

[Mesh](src/Divine.Engine.Desktop/Rendering/Mesh.cs) owns a vertex array, an interleaved static vertex buffer and a 32-bit unsigned element buffer. The public vertex format uses XYZ position at location 0, RGB color at location 1, UV texture coordinates at location 2 and a normal at location 3. The stride is 44 bytes. The two older constructors supply a zero normal. The desktop library owns the OpenGL handles. The core library stays independent of OpenTK.

Creation validates finite components, buffer sizes, complete triangles and index bounds before accessing OpenGL. Upload restores the previous vertex array and array buffer. Each vertex array keeps its own element binding. A failed upload releases any allocated objects. The source arrays stay with the caller.

`Draw` binds the mesh's vertex array and submits all indices with the active shader. It leaves the array bound. Creation, drawing and disposal require the creating window's current context on its owning thread. Dispose before context shutdown. Repeated disposal is safe.

The [sample renderer](samples/Divine.Window/TriangleRenderer.cs) uses the same aspect uniform for the original triangle and the gem. Changing the selection chooses a different mesh for the next draw.

## Instancing

[Mesh.DrawInstanced](src/Divine.Engine.Desktop/Rendering/Mesh.cs) draws a caller-supplied batch using the active shader and render state. Pass an array and a count from zero to the array length. Zero skips submission. The first nonempty batch creates a second vertex array that shares the mesh's vertex and index buffers. This keeps instancing attributes and divisors separate from ordinary draws. The mesh owns and releases both arrays and the instance buffer.

Each 80-byte `MeshInstance` supplies the four rows of a System.Numerics matrix as four GLSL columns at locations 4 through 7, followed by a custom vector at location 8. A divisor of one advances these attributes once per copy. The shader decides how to use the matrix. The [tower demo](samples/Divine.Window/CullingDemo.cs) precomputes the local-to-clip transform and packs the original tower ID and floor count into the first two vector components. The ID stays stable when culling changes the order of visible instances.

Each nonempty call streams the populated prefix into the same OpenGL buffer object, submits one indexed instanced draw, restores the previous array buffer binding and leaves the instanced vertex array bound. The caller can immediately reuse its managed array. Callers handle visibility, grouping and ordering. The existing shadow pass still submits its own individual caster draws.

## Textures

[Texture2D](src/Divine.Engine.Desktop/Rendering/Texture2D.cs) owns one RGBA8 image in the creating window. Upload checks the byte count and device size limit. Use `Update(rgba)` on the graphics thread to replace every pixel while keeping dimensions, storage and filtering. Both paths restore the texture binding, pixel unpack buffer and unpack layout on exit. The caller retains the source array or stream. Image decoding runs synchronously on the window thread before the device size check. Use trusted assets of known size.

The first input row maps to V = 0. No row flip or color space conversion is requested. Sampling uses clamped edges and either linear or nearest filtering with a single mip level.

`SetTexture` uses cached locations for active, non-array `sampler2D` uniforms. It validates the unit against the context limit, binds the texture and program, sets the uniform and preserves the active texture selector. Texture bindings belong to the context. Rebind when another draw has replaced a texture on the same unit. The program does not own the texture. Dispose each texture on the owning thread before graphics shutdown ends.

## Materials

[Material](src/Divine.Engine.Desktop/Rendering/Material.cs) stores an immutable RGBA multiplier and an optional reference to a 2D texture. Each color channel is finite and in [0, 1]. Materials own no OpenGL resources and do not require disposal. A textured material can be used only with programs from the texture's window. Bind it again after other draws replace the shared texture binding.

`ShaderProgram.SetMaterial` binds the program and writes the following active, non-array uniforms. A solid-only shader needs just the first row. A texture-capable shader needs all three.

| Uniform | GLSL type | Value |
| --- | --- | --- |
| `baseColor` | `vec4` | RGBA multiplier |
| `baseTexture` | `sampler2D` | Texture unit zero |
| `useBaseTexture` | `float` | 1 for textured, 0 for solid |

A solid draw leaves the unit's texture binding untouched. The shader must skip sampling when `useBaseTexture` is zero. Applying a textured material restores its map on unit zero and preserves the active texture selector. Matrices and other uniforms remain independent. Materials do not enable blending or provide lighting. The [cube sample](samples/Divine.Window/CameraDemo.cs) uses painted vertex tints when unlit and computes diffuse illumination when lit.

## Lights

[Lighting](src/Divine.Engine.Desktop/Rendering/Lighting.cs) supplies a GLSL 330 fragment helper. Pass world-space position and normal to `divineLight`. If a model transforms the mesh, transform its normal by the inverse transpose of the linear part of the model matrix. The helper normalizes the interpolated normal. A zero normal receives only ambient light.

`ShaderProgram.SetLights` replaces the ambient RGB, one optional directional light and up to four point lights. It checks active uniform types and sizes on first use and caches locations per program. Omitting the sun or the points clears their contribution. Light colors and intensity are finite, nonnegative linear values. A directional light's direction follows its rays. Each point light needs a finite world position and a positive finite range.

The returned RGB factor combines ambient and Lambert diffuse light. A point light at distance d below range r uses attenuation `(1 - (d/r)²)² / (1 + d²)`. Coincident points have no direction and contribute zero. Light falls to zero at the range boundary. Shadowing is optional. There is no specular term or automatic color conversion. The sample approximates gamma 2 by multiplying its display-space color by the square root of the lighting factor. The lamp orbit uses presentation time only.

## Shadows

[ShadowMap](src/Divine.Engine.Desktop/Rendering/ShadowMap.cs) owns a depth-only framebuffer, a 24-bit depth texture array and a depth shader. One orthographic layer covers the directional light. The coverage volume extends by the specified radius on each light-space axis from the center. Include both blockers and receivers inside this volume. Receivers outside it get full directional visibility.

Each point light reserves six 90° perspective layers in +X, −X, +Y, −Y, +Z, −Z order. The near distance is one thousandth of the light's range. The far distance equals the range. Allocation scales with resolution squared times one plus six layers per requested point light. Only opaque triangles cast shadows. Materials, transparency and vertex shader deformations are ignored in this pass.

`Render` tests each caster against each light layer independently. Always pass the full caster set because an object outside the camera can cast a visible shadow. `LastDrawCount` counts submissions across all layers of the last successful render. The caller retains ownership of meshes. The pass restores the draw framebuffer, viewport, program, vertex array, depth settings, culling and scissor enable state. The map stores its lights and matrices together. Reuse it across camera or material changes and refresh it when casters, coverage or lights change.

`SetShadowedLights` uses texture unit 1 for depth comparisons and leaves unit 0 available for materials. The fragment helper offsets receivers along their normals and averages a 3 × 3 neighborhood of linearly filtered depth comparisons. Visibility scales each direct light separately. Ambient light remains unchanged. Finite resolution and the offset can soften edges or separate a shadow slightly from its caster. Point-light filtering clamps to each face at seams.

## Frustum culling

[BoundingBox](src/Divine.Engine/Rendering/BoundingBox.cs) stores local, axis-aligned minimum and maximum positions. A mesh computes these once from referenced vertices during upload. With System.Numerics row vectors, the six OpenGL clip planes come from column W plus or minus columns X, Y and Z of `model * view * projection`. Testing the furthest local corner along each plane handles rotation, negative scale and shear without transforming eight corners or dividing by W. The test allows a small scale-dependent rounding margin near each plane.

`Mesh.DrawIfVisible` skips the matrix upload and draw when one plane excludes the whole box. Passing the test means potentially visible. A loose box or a mesh behind another object may still draw. For shaders that move vertices beyond the original bounds, test a larger box yourself or use unconditional `Mesh.Draw`. Culling only affects rendering. It never pauses simulation or changes scene membership.

The tower sample sets `WindowApplication.InstanceCounts` to submitted and total towers, and `DrawCounts` to actual calls and the equivalent individual draw count. The window formats these optional numbers when refreshing the frame stats title. The sample clears them when leaving that view.

## Mesh level of detail

[LodSelector](src/Divine.Engine/Rendering/LodSelector.cs) is a headless, stateless selector. It tests local bounds with the same `model * view * projection` matrix used for frustum culling. Fully clipped objects return −1. For a visible box, it projects all eight corners and measures the longer side in framebuffer pixels. The measurement includes the portion outside the viewport so sliding past the edge does not unnecessarily reduce detail. Near-plane intersections keep the finest level to avoid unstable perspective division.

Larger projected sizes select finer meshes. On first use, pass −1 for the previous level. At an exact threshold, the finer level wins. With a previous level, the default 10% hysteresis promotes at 110% of a threshold and demotes below 90%. The selector can cross several thresholds in one call. Store history separately for each view and object, and reset it when reusing an object slot.

[MeshLodGroup](src/Divine.Engine.Desktop/Rendering/MeshLodGroup.cs) holds a copy of the ordered mesh references and computes their combined bounds once. Supply variants in the same local space and keep them alive until the group is no longer used. The caller owns disposal. Applications can use individual draws or batch by selected mesh and compatible material.

The [globe demo](samples/Divine.Window/LodDemo.cs) uses thresholds of 340 and 70 pixels and meshes with 9,024, 1,520 and 224 triangles. It reports submitted and equivalent full-detail counts through `WindowApplication.TriangleCounts`. Full-detail mode still culls and updates automatic history. The demo changes geometry in discrete steps. There is no mesh generation from arbitrary assets, blending between variants, terrain streaming or simulation throttling.

### Globe descent

[CameraDemo](samples/Divine.Window/CameraDemo.cs) extends zoom past the orbit limit only for the globe. It holds the orbital direction at a positive radius and passes the remaining travel separately to [PlanetDescent](samples/Divine.Window/PlanetDescent.cs). Automatic travel uses presentation time and stops near the core. Manual zoom cancels it. Reversing the path returns to the original instanced scene.

The near view replaces the sphere with a curved 256 × 256 cell patch centered under the camera. Its vertex shader uses the orbital terrain noise, adds smaller ridges and estimates normals from nearby heights. The shader measures clearance from the surface at the center of the patch. A spherical cloud layer, horizon haze and sky provide atmospheric cues. The final view traces a widening shaft and a luminous sphere to illustrate the interior. This is a sample-only cutaway. There is no physical excavation, terrain streaming or simulation state. Orbit statistics are cleared while the near view is active.

## Perspective camera

[PerspectiveCamera](src/Divine.Engine/Rendering/PerspectiveCamera.cs) uses System.Numerics in the core library. The default eye is at the origin looking down negative Z with positive Y up. `LookAt` replaces the pose only after validating it. The vertical field of view is in degrees. The lens requires positive, ordered near and far distances. Near and far map to OpenGL normalized depth −1 and +1 respectively. Compute the aspect ratio from drawable framebuffer pixels on each draw.

For a System.Numerics row vector, compose `model * view * projection`. The desktop shader program caches active non-array `mat4` locations. `SetMatrix4` sends the rows in order. OpenGL reads them as columns so GLSL can multiply the matrix by a column vector. Do not transpose again.

The desktop host requests 24 depth bits. Set `DepthTestingEnabled` before drawing to opt into depth testing and a depth clear on each drawable frame. The host applies changes before the rendering callback. The default 2D path still clears color only.

The [sample](samples/Divine.Window/CameraDemo.cs) owns the orbit controls. It applies drag and wheel deltas once per event pump. Held keys use the previous presentation interval once per draw, capped at 100 ms to limit jumps after stalls. Camera motion never advances simulation time.

## Frame timing

[FrameClock](src/Divine.Engine/FrameClock.cs) uses monotonic timestamps after successful swaps. `WindowApplication.Timing` exposes the completed frame count, the interval between the last two swaps and the number of intervals per second measured over at least 500 ms. At startup, after suspension or after a mode change, the first frame has zero delta and FPS stays zero until the next sample. The frame count continues across resets. These measurements are independent of simulation time.

Set `FrameRateLimit` on the window thread. The default (`null`) requests VSync. Zero disables pacing. Values from 1 to 1000 disable VSync and set a software cap. The window waits for events until another frame is due, at most 100 ms per wait. Early input wakes the window and reaches `InputUpdated` immediately. The window checks the remaining interval again before drawing. Late frames start a fresh interval without catch-up swaps.

Set `ShowFrameStats` during construction to update the title on each new FPS sample. Only the sample enables this by default.

## Input and cursor lifetime

[InputState](src/Divine.Engine/Input/InputState.cs) uses .NET vectors and engine-owned key and mouse codes. The [desktop adapter](src/Divine.Engine.Desktop/WindowInput.cs) feeds it OpenTK events on the window thread. Key values follow GLFW physical key positions with US layout names. Text entry and keyboard layout translation are outside this API.

At the start of each update the window clears the previous edges and deltas. It pumps events, invokes `InputUpdated` and applies the selected cursor before presentation. Down state persists. A tap can produce both edges in one update. Repeated key-down events do not create extra presses. Pointer coordinates use window units, with the origin at top left. Movement and fractional scroll offsets accumulate independently.

Focus loss releases held buttons and keys, cancels capture, clears pending presses and scroll, and ignores background input. After a focus or capture transition the first motion establishes a new baseline. Capture is explicit and must be requested again after refocusing.

The desktop library embeds [Moga White](src/Divine.Engine.Desktop/Cursors/README.md) and caches the decoded cursor frames. It changes the native cursor only when the selected frame changes. Animation uses elapsed time independently of simulation. The sample owns the key bindings. Shutdown restores a standard cursor before disposing the window.

## Entity identity

The core [EntityId](src/Divine.Engine/Ecs/EntityId.cs) is an immutable value. Equality and hashing include the issuing registry, the zero-based slot index and the generation. The default ID is reserved. Registry tags are assigned once at construction with an atomic increment and a checked conversion to 32 bits. A tag distinguishes independent registries within the running engine. It carries no persistent identity across runs.

[EntityRegistry](src/Divine.Engine/Ecs/EntityRegistry.cs) stores slots in a growable list. Each slot contains a generation and either an occupied marker or a link in the free list. Creation takes an available slot first and advances its generation, or appends a slot at generation one. Destroying an entity invalidates the occupied marker immediately. At the maximum generation the slot is retired permanently. Other live IDs retain their indices even when the list grows.

ID validation takes constant time. Allocation takes amortized constant time. The table retains its capacity for reuse. Access each registry and its stores from one owning thread. Rendering visibility has no effect on identity.

## Component storage

The registry creates one [ComponentStore](src/Divine.Engine/Ecs/ComponentStore.cs) per requested non-nullable value type. Each store has two dense lists, one for owners and one for values. A sparse index maps the entity slot to the dense row plus one, reserving zero for absence. Each page covers 1,024 slots and is allocated on the first write in that range. The page directory grows to cover the highest slot used by the type.

Every access validates the full ID with the registry before indexing a page. Reads return a struct copy. Reference fields still point to the same objects. Storage does not dispose resources contained in a component. Row positions are internal because removing a component moves the last row into its place and updates the moved entity's index. Reads, replacement and removal take constant time. New entries can grow the lists or page directory. Allocated pages and list capacity stay available for reuse.

Destroying a live entity visits each registered store before invalidating the slot. This costs one removal check per registered component type, independent of the entity count. Stale and foreign IDs cannot touch the new occupant. Removing a single component leaves the entity and its other components alive.

## ECS systems

Each registry owns one [SystemGroup](src/Divine.Engine/Ecs/SystemGroup.cs). The host supplies `IEcsSystem` instances and calls `registry.Systems.Update(deltaTime)` on the registry's owning thread. The group passes the same registry and nonnegative `TimeSpan` to each system in scheduled order. It reads no clock and has no window or rendering dependency.

Registration uses reference identity. Distinct instances of the same type can coexist. Adding the same instance twice throws. Removing an absent instance returns false. Adding a removed instance puts it last in registration order with no dependencies. The host owns system instances and decides when to shut down the group.

During an update, systems can create and destroy entities and change components immediately. An exception stops the pass and propagates unchanged. No writes are rolled back. The host may retry an update without repeating initialization, or shut down the group.

## System scheduling

`AddDependency(system, prerequisite)` orders two instances registered in the same group. Each system waits for all its prerequisites. Among ready systems, the earliest registered runs next, including a system that just became ready. With no dependencies the order is exactly registration order. Rules belong to the group, so sharing a system between registries does not share its dependencies.

Adding a rule builds a candidate order using Kahn's topological sort with registration indices as priority queue keys. A self-dependency or longer cycle prevents a complete ordering. The group removes the proposed rule and throws before calling any system. Adding an existing rule or removing a missing rule returns false.

Changing membership or removing a rule invalidates the cached order. Removing a system also removes its incoming and outgoing rules. The next update rebuilds the order if necessary. Subsequent updates walk the cached array once without sorting. Execution stays synchronous, and the host decides when to run a step.

## ECS system lifecycle

[SystemGroup](src/Divine.Engine/Ecs/SystemGroup.cs) invokes optional `IEcsSystemLifecycle` hooks on the registry's owning thread. Call `Initialize` explicitly or let the first valid update start a group with hooks. Groups that only implement `IEcsSystem` keep their original update behavior, including edits between passes, unless explicitly initialized.

Initialization walks the cached schedule before any update. `IsInitialized` becomes true after startup succeeds and false when shutdown begins. Repeated initialization or shutdown calls outside callbacks are harmless. An active lifetime fixes membership and dependency rules so cleanup can follow the same schedule in reverse. Every callback rejects reentry and group edits. Systems may still work with entities and components.

If startup fails, the group calls `Shutdown` on the failing system and then on earlier systems in reverse order. Systems never reached during startup receive no callbacks. Normal shutdown also attempts all applicable cleanups even after failures. One error propagates unchanged. Multiple errors produce an `AggregateException` with the startup error first, if present, followed by cleanup errors in call order.

The host calls `Shutdown` even after an update failure. The [application lifecycle](#application-lifecycle) preserves both update and shutdown errors when the group is driven from the corresponding host callbacks. After shutdown the group can be edited and started again. Systems retain responsibility for their own resources. The registry keeps its entities and components unless callbacks explicitly change them. A system shared between registries must keep its per-registry state separate.

## Entity queries

An [EntityQuery](src/Divine.Engine/Ecs/EntityQuery.cs) stores references to the required and excluded component stores of one registry. At least one type is required. Repeating a term has no effect. Requiring and excluding the same type throws. Filters are immutable and can be reused across system updates.

Each pass selects the smallest required store and scans its dense owner rows. The other stores check each candidate's full ID through their sparse indices. A direct `foreach` uses a struct enumerator with independent state and no result buffer. Iteration order can change as stores grow, shrink or compact. A standalone `Matches` checks all conditions, including registry and generation.

Each successful attachment or removal advances the registry's membership counter and records that value on the changed store. An iterator captures the counter at creation. When it changes, the iterator checks its stores before reading another row. A change to a filtered store throws even if its count returned to the original value. Changes to other types and replacements of existing values are safe. Use `ToArray()` before destructive edits. A snapshot holds IDs only, so check liveness again if earlier edits may have destroyed a later target.

## ECS snapshots

[EntityRegistrySerializer](src/Divine.Engine/Ecs/EntityRegistrySerializer.cs) writes UTF-8 JSON. The host registers a unique case-sensitive name for each component type. Populated stores without a registration fail the save. Empty stores are skipped. The reader resolves names through the same explicit registrations. The document cannot choose a CLR type by name.

Version 1 contains a `version` number and an `entities` array. Each object represents one live entity. An empty object represents an entity without components. This example links the first entity to the second.

```json
{
  "version": 1,
  "entities": [
    { "parent": { "target": 2 } },
    { "label": { "text": "Planet" } }
  ]
}
```

The writer visits occupied slots in index order and sorts component names ordinally. A typed `EntityId` value becomes a one-based row number within this document. Zero represents `EntityId.None`. A destroyed or foreign target fails serialization. Runtime registry tags, slot indices and generations are absent. Row numbers can change across snapshots.

The reader parses the complete document in memory and creates every entity before decoding components. This supports forward links, cycles and self-references. Unknown versions, duplicate properties, unknown component names and invalid reference numbers fail the load. Only a complete new registry is returned. The host recreates systems, queries and resources for that registry.

Components use System.Text.Json with reflection, camelCase names, public fields and properties. Use JSON-compatible component contracts. Mark required members with `JsonRequired` where omission must fail. Optional members follow .NET defaults. Custom converters and ignored members are the host's responsibility. Entity references must be typed values, including in arrays. Dictionary keys of type `EntityId` and arbitrary object graphs are outside this format.

Save on the owning thread while the registry is stable. The writer batches output at entity boundaries. [AtomicFile](src/Divine.Engine/AtomicFile.cs) handles same-directory temporary files and replacement for both snapshot and configuration saves. Caller-owned streams stay open and provide no replacement guarantee. Use trusted snapshots sized for available memory. Format migration and whole-game persistence are outside this milestone.

## Physics world

[PhysicsWorld](src/Divine.Engine.Physics/PhysicsWorld.cs) owns one BepuPhysics simulation and one private buffer pool. The separate [physics library](src/Divine.Engine.Physics/Divine.Engine.Physics.csproj) has no window, renderer or game dependency. Its public API uses engine and .NET types. The [integration tests](tests/Divine.Engine.Tests/PhysicsWorldTests.cs) create bodies and inspect motion through that API.

The host provides a positive `TimeSpan` at construction and decides when to call `Step()`. Each call advances Bepu once using that duration in single-precision seconds and increments `StepCount` on success. The solver uses one substep and eight velocity iterations. The [callbacks](src/Divine.Engine.Physics/SimulationCallbacks.cs) apply [gravity](#gravity) and allow contact resolution for pairs with at least one dynamic body. Free motion has no damping.

Use each world on one thread. Dispose it with `using` to release the simulation before clearing its pool. Repeated disposal is safe. Stepping a disposed world throws `ObjectDisposedException`. Disposing one world leaves other worlds intact.

## Rigid bodies

[PhysicsWorld](src/Divine.Engine.Physics/PhysicsWorld.cs) creates [RigidBody](src/Divine.Engine.Physics/RigidBody.cs) instances at rest with identity orientation. Both body types accept optional collision geometry. The [rigid body tests](tests/Divine.Engine.Tests/RigidBodyTests.cs) exercise motion and lifetime without shapes.

- Dynamic bodies require positive mass and either a shape or a uniform moment of inertia. Mass and moments must have finite positive reciprocals. A linear impulse at the center changes velocity by impulse divided by mass. An angular impulse changes angular velocity according to the body's orientation and inertia.
- Kinematic bodies follow prescribed velocities. Their mass and moment of inertia properties are null. Applying an impulse throws `InvalidOperationException`.
- Pose and velocity edits take effect immediately. Positions and velocities use finite world-space vectors. Angular velocity is in radians per second. Orientation uses a quaternion normalized on assignment. Its squared length must be a positive normal float. An impulse that would overflow velocity is rejected and the previous velocity restored.

`BodyCount` tracks live public bodies. Each reference resolves its Bepu handle through its owner so storage relocation is safe. `RemoveBody` returns false for a foreign or already removed body. Successful removal detaches the reference before the handle can be reused. Removal or world disposal makes `IsAlive` false and subsequent pose, velocity or impulse operations throw `ObjectDisposedException`. Use the same owning thread as the world.

## Collision shapes

[CollisionShape](src/Divine.Engine.Physics/CollisionShape.cs) describes immutable geometry centered on a body. The [shape table](README.md#use-collision-shapes) defines dimensions and local axes. Dimensions must be positive with normal single-precision squares. `RigidBody.Shape` is fixed at creation and is null for a shapeless body. Direct position or orientation edits refresh collision bounds.

Each body registers its own primitive in its world's shape store. It is safe to reuse the same description in multiple worlds. A failed body insertion releases its registration. Removal releases the body first and then its shape. World disposal releases all remaining registrations.

For dynamic bodies Bepu computes the inverse inertia tensor from geometry and mass. `PrincipalMomentsOfInertia` gives the moments around local X, Y and Z. The scalar `MomentOfInertia` is available only when all three are equal. Both properties are null on kinematic bodies.

The [collision tests](tests/Divine.Engine.Tests/CollisionShapeTests.cs) measure closest approach during an impact. Solver corrections can cause small overlaps and rebound. Use a short step relative to travel speed and object size.

## Physics contacts

The [contact tracker](src/Divine.Engine.Physics/ContactTracker.cs) collects points on the simulation thread during collision detection. It publishes the [results](src/Divine.Engine.Physics/PhysicsContact.cs) when `Step()` succeeds. Coordinates describe the bodies before the solver updates their poses. Read the lists after each step on the owning thread. They are empty before the first step and cleared on disposal. They retain no event history across steps.

Both bodies must have shapes and at least one must be dynamic. A minimum detection margin of 0.00001 world units lets Bepu inspect stationary shapes at exact tangency. Negative depths indicate a gap and are excluded from reports. A predicted collision may affect velocity before the engine reports touching. A sleeping pair retains its previous points while both bodies remain asleep.

- `Contacts` contains every reported point. The normal points from `BodyA` to `BodyB` in world space. Pair order is stable for the bodies' lifetimes. List order is unspecified.
- `ContactEvents` contains one event per pair present in either of the last two steps. A new pair reports `Began`. A continuing pair reports `Persisted` even if individual points change. Each uses the current deepest point. A pair that disappears reports `Ended` once with its previous deepest point.
- Moving or removing a body leaves the last completed step's data intact. Removal ends the pair on the next step. The tracker keys pairs by body object identity so a replacement using a recycled handle starts a new contact. Copied records retain the original body references. Inspect `IsAlive` before using those bodies.

## Raycasts

[PhysicsWorld](src/Divine.Engine.Physics/PhysicsWorld.cs) casts a finite ray against the current poses of shaped dynamic and kinematic bodies, including sleeping bodies. Direct pose edits are visible immediately, even before the first step. Queries run on the owning thread and leave time, velocities and contact reports unchanged. The world owns a single lookup from Bepu handles to live shaped bodies for both raycasts and contact tracking.

Use a finite origin, a finite nonzero direction and a finite positive maximum distance. The world scales the direction before normalizing it so very large and small magnitudes work. The range includes the endpoint. The optional `ignore` argument compares body references, so removed or foreign bodies cannot hide a local body using the same handle.

- `Raycast` shortens the search as closer hits arrive. On a miss it returns false and sets the output to the default value. Read the output only on success.
- `RaycastAll` returns a caller-owned array sorted nearest first, with one result per hit body and an empty array on a miss. Both queries break equal-distance ties by internal handle. This order can change when a body is replaced.
- A [RaycastHit](src/Divine.Engine.Physics/RaycastHit.cs) captures distance, position and outward normal at query time. A ray starting inside a body reports zero distance at the origin with a zero normal. The body reference remains live until removal or world disposal. Check `IsAlive` before using a stored hit to access the body's current pose.

## Physics constraints

The [joint methods](src/Divine.Engine.Physics/PhysicsWorld.Constraints.cs) connect two different live bodies in one world. At least one must be dynamic. A stationary kinematic body can serve as a pivot. Shapes are optional. Adding a joint leaves normal collision filtering in effect, so avoid joint targets that force solid shapes to overlap.

- A distance constraint targets a positive center-to-center distance. A distance limit allows free travel between a nonnegative minimum and a strictly greater maximum. Distances must be finite.
- Ball sockets and hinges convert a world-space anchor into a local offset on each body at creation. Hinges also normalize the supplied nonzero world axis and store it in each local frame. The joint follows the bodies as they move.
- A weld captures the second body's position and orientation relative to the first. Moving the first body changes the target pose of the second.

The solver corrects errors over simulation steps. Joints use critical damping and a spring frequency capped at the lower of 30 Hz and one quarter of the simulation step rate. Small errors can remain during motion. Use shorter steps for fast motion or long chains.

Each [PhysicsConstraint](src/Divine.Engine.Physics/PhysicsConstraint.cs) exposes its kind, endpoints and lifetime. `ConstraintCount` counts explicit joints only. The world tracks joints by endpoint and removes them from the solver before releasing a body. `RemoveConstraint` returns false for a foreign or already removed joint. World disposal invalidates every joint. Use the owning thread for all operations.

## Gravity

Each [physics world](src/Divine.Engine.Physics/PhysicsWorld.cs) has a uniform `Gravity` vector in world units per second squared. The default is zero. Both the vector and its product with the step duration in seconds must be finite. Assignments after disposal throw `ObjectDisposedException`.

The [velocity callback](src/Divine.Engine.Physics/SimulationCallbacks.cs) adds gravity times the integration interval to dynamic bodies' linear velocities. Acceleration is independent of mass and shape. Gravity leaves angular velocity and prescribed kinematic motion unchanged. Contacts and joints can counteract gravity during the same step. A free body moves using its updated velocity, so smaller steps reduce the position error during a fall.

Changing the vector wakes sleeping groups and resets pending sleep decisions before the next step. Assigning the same value does nothing. The setter leaves positions, velocities, step count and published contact data intact. The [gravity tests](tests/Divine.Engine.Tests/GravityTests.cs) cover changes in flight, sleeping bodies, landing, liftoff and joint release. Spatially varying gravity and attraction between bodies are outside this milestone.

## Physics debugging

[PhysicsWorld.CollectDebugLines](src/Divine.Engine.Physics/PhysicsWorld.Debug.cs) clears and fills a caller-owned list on the owning thread. Each segment contains two world positions and a layer. The list has no references to live bodies. Copy it or transfer ownership before another thread reads it. Collection is opt-in and does not step the simulation, wake bodies or consume contact events.

- The world indexes every live body by handle. The body layers distinguish active dynamics, sleeping dynamics and kinematics. Shapeless bodies have three short local axes. Shaped bodies use oriented wireframes with 32 segments per circle.
- Velocity lines start at body centers and show linear velocity times 0.1 seconds. Constraint lines connect current centers once per joint. They show connectivity only. Anchors and joint limits are omitted.
- Contact lines start at the last successful step's contact positions and extend one unit along the normal from A toward B. The points can precede pose correction. Removing either body hides the line immediately while preserving the original contact report.

The [sample controller](samples/Divine.Window/PhysicsDemo.cs) advances its own world in 10 ms steps using elapsed time, accepting at most 100 ms per update after stalls. Switching views or losing focus suspends the clock. The [viewer](samples/Divine.Window/PhysicsView.cs) projects the selected lines orthographically and batches the strokes and labels through one instanced quad draw. It shows hidden edges and has no simulation clock. The desktop and physics libraries remain independent.

## Terrain noise

[TerrainNoise](src/Divine.Engine/Terrain/TerrainNoise.cs) provides immutable, double-precision value noise in the core library. Sampling has no mutable random state or graphics dependency. Workers can share an instance and evaluate positions in any order. The [reference tests](tests/Divine.Engine.Tests/TerrainNoiseTests.cs) pin representative values and compare independent samplers.

Each octave uses the signed 32-bit seed and octave index to choose a separate field. Integer lattice coordinates select corner values through fixed unsigned arithmetic. Flooring handles negative coordinates. Quintic interpolation blends adjacent corners. The weighted average lies in [−1, 1]. `Sample2D(x, y)` is the Z = 0 plane of `Sample3D`.

| Setting | Default | Meaning |
| --- | --- | --- |
| Frequency | 1 | Positive finite lattice cells per world unit in the first octave |
| Octaves | 1 | Number of layers, from 1 through 16 |
| Lacunarity | 2 | Frequency multiplier per layer, finite and at least 1 |
| Persistence | 0.5 | Weight multiplier per layer, greater than 0 and at most 1 |

Every octave frequency must remain finite. Each coordinate scaled by the highest frequency must have magnitude below 2^52. Invalid inputs throw `ArgumentOutOfRangeException`. To match adjacent regions, sample identical global coordinates along shared edges. Treat changes to the algorithm or settings as changes to generated worlds.

The [F4 preview](samples/Divine.Window/NoiseDemo.cs) samples a rotated 1200 × 540 grid at base frequency 1/180 and persistence 0.57. Two texture channels store a 16-bit height. The shader displays grayscale or derives contours and lighting from neighboring samples. The preview has no terrain mesh, collision or streaming. The existing globe uses its own illustrative shader.

## Terrain chunks

[TerrainChunkGrid](src/Divine.Engine/Terrain/TerrainChunkGrid.cs) partitions the horizontal X/Z plane into square chunks. Each axis uses a signed 32-bit chunk index. The default is 64 cells per side at one world unit per cell. Choose 1–1024 cells per side and a positive finite spacing with a finite product. The noise sampler's coordinate limits still apply.

- A chunk with N cells per side stores (N + 1)² normalized double heights in rows of increasing Z, with X varying fastest. Read a local sample with `chunk[x, z]` or the whole field through the read-only `Heights` span.
- Each sample uses the global integer index `(long)chunkIndex * N + localIndex` before multiplying by cell size. Independent neighbors evaluate identical coordinates on shared edges and corners. The grid has no cache or mutable state and supports concurrent generation.
- `GetCoordinate` uses floor division and checks the neighboring boundaries to account for rounding. A boundary belongs to the chunk starting there. For example, immediately west of X = 0 the chunk index is −1.

[TerrainChunkWindow](src/Divine.Engine/Terrain/TerrainChunkWindow.cs) starts empty. A call to `MoveTo` on the owning thread retains overlapping chunks, generates missing chunks synchronously and reports added and removed coordinates plus the reuse count. The window includes its center and the specified number of neighbors on each side along each axis. A failed move preserves the previous center and snapshot. Moving to the same center reuses the existing snapshot. `Clear` releases the window's references. Previous snapshots remain usable while callers retain them.

One window allows up to 128 MiB of height samples. This excludes collection overhead, previous snapshots and temporary data during movement. The [F5 preview](samples/Divine.Window/ChunkDemo.cs) combines 21 chunks into one texture for the [height map renderer](samples/Divine.Window/HeightMapView.cs). Each shared edge occupies one row or column so the shader can use samples from both sides for lighting. No terrain mesh, collision geometry or background loading is created.

## Terrain meshes

The core [TerrainMesh](src/Divine.Engine/Terrain/TerrainMesh.cs) builds immutable, chunk-local geometry without a window. An N × N grid has (N + 1)² vertices in sample order and 6N² unsigned 32-bit indices. Two counterclockwise triangles face +Y per cell and share the diagonal from (x + 1, z) to (x, z + 1). UVs span the unit square per chunk with U increasing along X and V along Z.

Y is the signed noise height times a finite, nonnegative scale. The local bounds enclose the scaled vertices. Normals use central differences with the grid spacing. At each edge the builder samples one step beyond the chunk using the same global sample indices as its neighbor. This requires an extra sample within the [noise domain](#terrain-noise) but allows independently generated neighbors with equal scales to agree on their edge normals.

Positions use single precision. Cell size must fit a positive normal float and chunk extent must fit a finite float. Keep the double precision origin separate and subtract a nearby reference point before converting translations to floats. The [desktop upload](src/Divine.Engine.Desktop/WindowApplication.cs) copies positions, normals, texture coordinates and indices into a standard mesh with white vertex colors.

The [F6 viewer](samples/Divine.Window/TerrainDemo.cs) uses a moving window of 49 chunks, each 64 cells across. When the center changes it releases evicted meshes, uploads new ones and updates translations. Generation is synchronous and produces no collision shapes.

## Terrain level of detail

Call `CreateLod(sampleStride)` on a full [terrain mesh](src/Divine.Engine/Terrain/TerrainMesh.cs). Stride 1 returns the original. Larger strides must divide the chunk's cell count and leave at least two cells across. Each reduced mesh copies the original positions, normals and UVs for the retained samples and recomputes its local bounds.

For N cells across and stride S, the regular interior has N/S − 1 vertices per row. The builder walks the perimeter in four runs of N unit edges. Each edge connects to an interior vertex, with an extra triangle at every change of interior vertex. This preserves identical edge segments even when the adjacent chunk jumps straight from fine to low detail. No neighbor lookup or mesh rebuild is needed during selection. The perimeter sets a lower limit on triangle count.

F6 caches three variants per chunk at strides 1, 2 and 4. The [mesh selector](#mesh-level-of-detail) uses the combined bounds and thresholds of 580 and 300 framebuffer pixels with a 10% margin. Each chunk tracks its own previous selection, including during the full-detail override. Reset clears that history. Visible chunks cast shadows at their displayed resolution. Culled chunks can still cast shadows and use full detail. The sun shadow map refreshes when the active region or caster meshes change.

The wireframe program uses the optional geometry stage of `CreateShaderProgram(vertexSource, fragmentSource, geometrySource)` to label the three corners of every triangle. Interpolated barycentric coordinates locate actual edges, including the irregular perimeter triangles. The shaded view skips this stage. Triangle counts exclude shadow and overlay draws. Detail changes can cause visible jumps because levels switch without blending.

## Spherical surfaces

[SphericalTerrain](src/Divine.Engine/Terrain/SphericalTerrain.cs) maps six cube faces to a sphere centered at the origin. Each face has `PatchesPerSide` patches along each axis and `CellsPerFace` cells across. The generator accepts zero-based patch X and Y. The resulting [TerrainMesh](src/Divine.Engine/Terrain/TerrainMesh.cs) stores these as `Coordinate.X` and `Coordinate.Z`, sets `Face` and `Radius` and leaves both planar origins at zero. Planar meshes have a null face and zero radius. All spherical patches share one planet-local transform. UVs run from zero to one within each patch.

For sample indices x and y from zero through N = `CellsPerFace`, form u = 2x − N and v = 2y − N. Rotate the integer components before normalizing so adjacent faces agree bit for bit along reversed edges and at all eight corners.

| Face | Cube position |
| --- | --- |
| +X | (N, −v, −u) |
| −X | (−N, −v, u) |
| +Y | (u, N, v) |
| −Y | (u, −N, −v) |
| +Z | (u, −v, N) |
| −Z | (−u, −v, −N) |

For unit direction d and base radius R, the surface radius is R + HeightScale × Noise.Sample3D(Rd). `GetPosition` evaluates this field in any finite nonzero direction. Between vertices the sampled radius can differ from a flat triangle. Normals use central differences along the three planet axes, spaced R/N from the sample, then project the gradient onto the tangent plane. This keeps normals independent of face orientation. Zero height scale skips noise and gives radial normals. [Reduced meshes](#terrain-level-of-detail) preserve the full perimeter.

The radius and minimum displaced radius must be positive normal floats. Height scale must be nonnegative and smaller than the radius. The maximum radius must remain finite. Each patch has 1–1024 cells across with at most 65,536 cells across a face. The [noise domain](#terrain-noise) must cover the normal samples as well as the reference sphere.

The [F7 viewer](samples/Divine.Window/SphereDemo.cs) caches 96 patches with three detail levels each. It shares [mesh selection and shadow updates](samples/Divine.Window/TerrainTile.cs) with F6 and uses 145 and 80 pixel thresholds. Counts include submitted patches on the far side of the planet. Depth testing hides the far side. Seed and relief changes rebuild the surface synchronously. The [globe descent](#globe-descent) remains a separate sample.

## Planetary atmospheres

[PlanetAtmosphere](src/Divine.Engine/Rendering/PlanetAtmosphere.cs) describes two exponential density profiles around a sphere. Radius, thickness and scale heights share the scene's length unit. RGB Rayleigh coefficients and the neutral Mie coefficient use inverse length. Anisotropy is strictly between −1 and 1 and controls the forward scattering of aerosols. The F7 settings exaggerate the shell thickness to make the limb visible from orbit.

`SunTransmittance` accepts altitude in the shell and the cosine between the outward radial direction and the sun. It returns zero when the base sphere blocks the ray. Otherwise it integrates both densities over 64 intervals to the top of the shell and applies exponential extinction per channel. Intervals are shorter near the observer.

[AtmosphereMap](src/Divine.Engine.Desktop/Rendering/AtmosphereMap.cs) stores this result in a 256 × 96 linear-filtered RGBA8 texture. Columns span sun cosine −1 to 1. Rows use the square root of normalized altitude to give the dense lower layers more resolution. A profile change requires a new map. Camera movement and sun direction changes reuse it. The default binding is texture unit 2, leaving units 0 and 1 for material and shadow maps. `ShaderProgram.SetVector3` binds active, non-array GLSL vec3 uniforms.

Call `divineAtmosphere(eye, ray, limit, toSun, sunlight, background)` with a planet-centered eye, unit directions, a distance limit, linear sun intensity and linear background color. The shader clips the camera ray to the outer sphere and the first opaque surface supplied by the caller. It integrates 16 midpoint samples with Rayleigh and Henyey–Greenstein phase functions, attenuating the background and adding scattered light. A miss returns the background unchanged. Use `divineSunTransmittance` separately on the direct surface light.

The [F7 viewer](samples/Divine.Window/SphereDemo.cs) shades terrain first and draws the sky at far depth. It uses the actual terrain distance for the view path and a spherical occluder for the atmospheric sunlight lookup. Below the reference radius density stays at its base value. The renderer approximates single scattering. It omits multiple scattering, weather and clouds. The horizon camera stays above the maximum terrain radius and switches views directly.

## Water

The [ocean shader](src/Divine.Engine.Desktop/Rendering/OceanShader.cs) evaluates four directed waves using a shared world-space phase and deep-water dispersion. Pass a radial unit vector for spherical water or +Y for a plane. Each wave perturbs both height and horizontal position. The normal approximates the slope. Fragment shading adds filtered ripples, a Fresnel reflection of the sky, sun highlights, depth tint and foam. The [planet](samples/Divine.Window/SphereDemo.cs) reprojects a second copy of the terrain geometry in the vertex shader. Depth testing exposes the islands. The difference in radii approximates water depth. Water submits every patch because terrain culling bounds can miss raised water.

[SphFluid](src/Divine.Engine.Physics/SphFluid.cs) is a bounded, weakly compressible smoothed particle hydrodynamics solver. It uses meters, seconds, 1000 kg/m³ rest density and constant downward gravity. A linked grid with cells twice the particle spacing finds neighbors for a poly6 density pass and a symmetric pressure and viscosity pass. Wall support is approximate. The step must be positive and at most one quarter of the kernel radius divided by the model sound speed (11 m/s). A speed cap limits unstable motion. Read the position and velocity spans on the simulation thread before the next step.

Advance the rigid world first. Each fluid step can accept one live sphere. Contact projects penetrating particles outward and exchanges normal impulses with a dynamic body. A kinematic sphere keeps its prescribed velocity. Contact is discrete and omits friction, torque and continuous collision detection. Keep speeds moderate and give the rigid world its own floor. This model approximates displacement and rebound in a small box.

### Position-based water

The [F8 close-up](samples/Divine.Window/WaterDemo.cs) uses [PositionBasedFluid](src/Divine.Engine.Physics/PositionBasedFluid.cs). The sample advances time in fixed 5 ms increments and limits catch-up to 50 ms. Drawing never steps the simulation. The independent SPH API above remains available.

The solver predicts positions under gravity, caches neighbors within two particle spacings and performs three density projections. The poly6 support radius is 1.6 spacings. Corrections account for particle volume and only resist compression, allowing separation at the surface. Each iteration projects particles out of the sphere and against tank walls. Corrected positions give velocities, followed by neighbor smoothing and a guard limiting travel to 0.45 spacings per step. Wall support and incompressibility are approximate.

An approaching sphere can split nearby surface cells into eight children at half spacing. Each inherits its parent's velocity and one eighth of its volume. The sample budgets 48 splits. The children persist until reset and share the same kernel radius. The live particle count can change after any step. Read `Positions`, `Velocities` and `VolumeFractions` together on the simulation thread.

Advance the rigid world first. The solver estimates buoyancy from the spherical volume between the floor and the resting water plane, using 1000 kg/m³ and gravity of 9.81 m/s². Drag uses the sphere velocity relative to nearby water. Entry resistance and wave damping use the waterline area. A fraction of the incoming displacement drives an outward surface jet. This coupling approximates pressure and does not conserve combined momentum exactly. Keep one sphere within the horizontal tank footprint. The force model omits side clipping, torque and continuous collision detection.

[FluidSpray](src/Divine.Engine.Physics/FluidSpray.cs) tracks decaying foam and emits bounded, massless droplets from rising water. [RippleField](samples/Divine.Window/RippleField.cs) propagates local vertical flow beyond the box with a damped 2D wave equation. The [renderer](samples/Divine.Window/SplashView.cs) blends weighted upper particle heights, foam and ripples into the surrounding ocean through a 96 × 96 texture. The distant waves do not drive the local solver. The box is independent of the planet and its boundaries can reflect waves. The sample switches views directly.

## Space-to-surface transitions

[PlanetApproach](src/Divine.Engine/Rendering/PlanetApproach.cs) samples a planet-local camera pose at progress 0 through 1 without owning a clock. The destination and projected tangent heading define a great circle. The camera transports its frame along that arc, preserving orientation at the poles. The path eases at both ends, reduces radial clearance geometrically and tilts from the center toward the horizon. Reversing progress with the same inputs retraces the path.

[GetMeshRadius](src/Divine.Engine/Terrain/SphericalTerrain.cs) inverts the cube projection, locates the finest cell and selects the same diagonal used by [TerrainMesh](src/Divine.Engine/Terrain/TerrainMesh.cs). Interpolating reciprocal depth on that triangle gives the rendered radial distance without constructing the patch. The continuous noise sample can differ between vertices. Supply a water envelope that includes the maximum crest. The [ocean shader](src/Divine.Engine.Desktop/Rendering/OceanShader.cs) bounds displacement by 0.20 m for its current amplitudes.

The [F9 viewer](samples/Divine.Window/FlightDemo.cs) reuses the [planet renderer](samples/Divine.Window/SphereDemo.cs) with one fixed, full-resolution mesh per patch. Keeping the same triangles prevents visible geometry changes and keeps the clearance calculation consistent. Frustum tests include a separate margin for displaced water. The lens widens and the near plane moves closer during descent. Fine rock and wave detail fades in near the eye. The sample rotates the route when steering so reversing starts from the new location.

Flight uses presentation time and limits movement after a stall to 100 ms per update. Changing views or losing focus resets elapsed time. The radial guard is for camera placement only. The sample keeps all 96 patches resident on a 100 m reference sphere. It has no ground contact dynamics, terrain streaming or astronomical coordinate system. F7 and F8 retain their own camera controls and detail selection.

## Double precision

[WorldPosition](src/Divine.Engine/Astronomy/WorldPosition.cs) represents a point in metres. Subtract two points to get a [Vector3d](src/Divine.Engine/Astronomy/Vector3d.cs) displacement. Adding a displacement to a point yields another point. Both are immutable value types with finite components, exact equality and a zero default. Register them like other components to preserve the doubles in ECS snapshots.

Use `point.ToLocal(reference)` at a single-precision boundary. It subtracts first and rounds once per component. Choose a nearby reference shared by all inputs to the local operation. Conversion throws `OverflowException` if rounding produces infinity. Nonfinite components, including vector arithmetic overflow, are rejected with `ArgumentOutOfRangeException`. Scalar results follow double arithmetic. Normalization rescales before measuring length and rejects zero.

At 150 billion metres, adjacent doubles along X are about 0.031 mm apart. A 10 mm step is approximately 10.010 mm after adding it to that coordinate. Subtraction cannot recover detail already lost in storage.

## Floating origin

[FloatingOrigin](src/Divine.Engine/Astronomy/FloatingOrigin.cs) owns the double-precision reference for one local scene. Use it on one thread. Call `Follow` with an absolute focus before preparing local state. Reaching the configured three-dimensional radius moves the reference directly to the focus in one shift. `Recenter` bypasses the radius. Both return null when no shift occurs. If the displacement overflows double precision the operation fails before changing the reference or counter.

The shift displacement is the new origin minus the previous one. Rebuild local positions from authoritative `WorldPosition` values against the new origin. For a cached local point, `OriginShift.Rebase` subtracts the displacement in double precision before rounding to float. Use one method per point per shift. Directions and velocities stay fixed. `ToWorld` maps local metres back to the current world reference, subject to double rounding. Repeated edits to float caches can accumulate error.

The [F6 viewer](samples/Divine.Window/TerrainDemo.cs) follows the center chunk midpoint on the base plane with a radius of 128 m. Mesh translations, camera, shadow coverage and edge fading share the same reference. Noise sampling stays in grid coordinates. Switching sites creates a new local scene. The F9 flight is independent.

If a rigid-body scene shares this reference, the host calls [PhysicsWorld.ShiftOrigin](src/Divine.Engine.Physics/PhysicsWorld.cs) once between steps with the same displacement in local physics units. The method validates positions before mutation, wakes bodies, updates query bounds and translates published contacts, events and pair history. Joints store relative anchors. No step runs and no event is generated. Existing copies of contacts, ray hits and debug lines retain their old coordinates.

Keep local shifts small and representable in single precision, for example whole-metre chunk offsets. A long jump may exceed float range or erase separation between local bodies. For a distant teleport, rebuild the local scene from world data. The host manages any independent particle systems and external caches.

## Astronomical rendering

[AstronomicalCamera](src/Divine.Engine/Rendering/AstronomicalCamera.cs) uses a world-space eye, forward and up directions, vertical field of view in degrees and framebuffer aspect ratio. It subtracts the eye before projecting a sphere and expresses the result in units of center distance. The angular radius is the arcsine of radius divided by distance. Conservative bounds come from a view-aligned box clipped to the screen. A positive result can include empty corners. The exterior pass skips enclosing bodies and projections too small to represent in the float bounds.

Create [AstronomicalRenderer](src/Divine.Engine.Desktop/Rendering/AstronomicalRenderer.cs) on the graphics thread with depth testing enabled. Supply GLSL 330 functions `vec3 shadeSky(vec3 ray)` and `vec3 shadeSphere(vec3 ray, vec3 normal)` without a version directive. They return RGB using world-space unit vectors. Use the owned `Program` to set material uniforms. Names starting with `astro` are reserved. Dispose the renderer before graphics shutdown.

1. Draw the sky and opaque bodies using the same camera. Each potentially visible body submits a bounded quad. The shader measures the ray's perpendicular distance to the center in body radii and discards misses.
2. The near intersection distance determines depth. Computing the logarithm of the surface distance on the CPU avoids subtracting nearly equal floats near the surface. The shader adjusts it for the actual ray. Depth uses base-two exponents from −20 to 100 in metres, with space reserved for the sky. Distances beyond the range clamp and surfaces within a depth quantization interval can tie.
3. Call `FinishBackground()` to clear the depth buffer and retain colour before drawing the local scene. This separate pass assumes local geometry is in front of the astronomical background. It does not blend transparent shells or intersect local meshes with distant bodies.

Use absolute positions for the observer and bodies, including when a local scene uses a floating origin. The [F10 demo](samples/Divine.Window/AstronomyDemo.cs) changes the common translation without changing relative coordinates. The [procedural shader](samples/Divine.Window/AstronomyDemo.Surface.cs) illustrates material and lighting choices for spheres. The viewer has no automatic handoff to surface meshes.

## Orbits

[KeplerOrbit](src/Divine.Engine/Astronomy/KeplerOrbit.cs) is an immutable two-body solution. It reduces signed time modulo the supplied period, solves Kepler's equation by bounded bisection and differentiates the ellipse analytically. The periapsis direction and projected normal determine the plane. Callers compose relative offsets and velocities at a shared instant before camera projection. Orbit sampling has no clock, graphics or rigid-body dependencies.

F10 owns playback time and suspends it while unfocused or in another demo. The sample uses a circular planet orbit and an eccentric moon orbit. It ignores mutual perturbations and collisions. At distant translated sites, moving positions round to the nearest representable world coordinates.

## Simulation and presentation

- The simulation owns time and authoritative state. Pause, time acceleration and fixed steps belong to the simulation clock. Camera movement and frame rate must not advance the world.
- Physics updates bodies and constraints at defined simulation steps. Rendering consumes state for presentation. Input and debug tools request changes through public operations.
- Keep world coordinates precise at astronomical scales. Convert to camera-relative coordinates at the rendering boundary in the astronomical systems phase.
- Rendering detail and simulation detail are separate choices. An off-screen world can still advance. The engine schedules work at different levels of detail, while the game defines what an aggregate model preserves.

## Integration and validation

Expose engine services through a public C# API. Keep OpenGL calls inside rendering and BepuPhysics integration inside physics. Introduce each boundary with its first tested use.

Use an adjacent project reference for local integration once projects exist. For reproducible builds, the game records the exact tested engine commit. Document migration steps for breaking API changes. Validate engine changes first, then test the game against that revision.

Keep headless logic tests separate from checks that need an OpenGL context or physical GPU. Profile on the target laptop before committing to performance budgets.

The [ECS benchmarks](BENCHMARKS.md) use the public core API. The standalone executable owns the BenchmarkDotNet dependency. Timed runs report complete batch costs. CI runs [workload checks](benchmarks/Divine.Engine.Benchmarks/WorkloadChecks.cs) to verify populations, component values and callback order independently of machine speed.

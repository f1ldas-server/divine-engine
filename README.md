# Divine Engine

Divine Engine is a custom C# engine for large-scale 3D simulations. Its first application is [Divine Syntax](https://github.com/f1ldas-server/divine-syntax). The engine will own reusable systems such as rendering, physics and scheduling. Game rules belong in the game repository.

The target is .NET 10 in Visual Studio on Windows 11. The reference laptop has a Core i5-13420H, an RTX 2050 with 4 GB of VRAM, 16 GB of RAM and a 1920 × 1080 display at 144 Hz.

## Build and test

Install the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0). Run these commands from the repository root in PowerShell or Bash.

```sh
dotnet restore Divine.Engine.slnx
dotnet build Divine.Engine.slnx --configuration Release --no-restore
dotnet test Divine.Engine.slnx --configuration Release --no-build --filter "Category!=GPU&TestCategory!=GPU"
```

On Windows, open [Divine.Engine.slnx](Divine.Engine.slnx) in Visual Studio 2026 with .NET 10 installed. Use **Build → Build Solution**, then **Test → Run All Tests** on a desktop with OpenGL 3.3 support. To run just the graphics tests from the command line, use `dotnet test Divine.Engine.slnx -c Release --no-build --filter "TestCategory=GPU"`. The small test windows open and close automatically.

## Orbits

[KeplerOrbit](src/Divine.Engine/Astronomy/KeplerOrbit.cs) returns displacement and velocity relative to a focus at any signed time since closest approach. Use consistent units throughout. This example uses metres and seconds.

```csharp
using Divine.Engine.Astronomy;

var orbit = new KeplerOrbit(20_000_000, 0.1, 27_000, new(1, 0, 0), new(0, 1, 0));
var planet = new WorldPosition(150_000_000_000, 0, 0);
var state = orbit.Sample(6_750);
WorldPosition moon = planet + state.Offset;
Vector3d relativeMetresPerSecond = state.Velocity;
```

The first vector points from the focus toward closest approach. The second gives the orbital normal by the right-hand rule. For a moving planet, sample both orbits at the same time and add the parent's velocity to the moon's relative velocity. The caller supplies the period. Circular and elliptical paths are supported for eccentricity from zero up to but excluding one.

## Astronomical rendering

Press **F10** in the sample or run this command from the engine directory.

```sh
dotnet run --project samples/Divine.Window -c Release -- --astronomy
```

The [viewer](samples/Divine.Window/AstronomyDemo.cs) places a fictional planet with a 6,371 km radius 150 million km from a star. The moon has a 1,280 km radius. Playback starts paused. The camera follows the planet in views 1 and 2 and the moon in view 3. The eclipse is aligned at time zero. Clouds, terrain colours, night lights and the atmospheric glow are procedural shading. Altitude is the distance above the planet's spherical surface.

| Control | Action |
| --- | --- |
| 1 | Frame the planet and moon |
| 2 | Look across the horizon from about 400 km up |
| 3 | See the moon cover part of the star |
| Left drag and mouse wheel | Look around and zoom |
| Space | Play or pause at 900 simulated seconds per second. The moon takes 30 real seconds per orbit. |
| T | Translate the observer and all three bodies a trillion kilometres per axis. At time zero the scene should stay identical |
| R | Pause and restore the starting view, time and position |
| F10 | Return to the standard sample |

Use the [astronomical camera](src/Divine.Engine/Rendering/AstronomicalCamera.cs) without a graphics context to measure a body's angular radius in radians.

```csharp
using System;
using Divine.Engine.Astronomy;
using Divine.Engine.Rendering;

var eye = new WorldPosition(150_000_000_000, 0, 0);
var camera = new AstronomicalCamera(eye, new(-1, 0, 0), new(0, 1, 0), 40, 16.0 / 9);
if (camera.TryProject(default, 696_000_000, out var star))
    Console.WriteLine(star.AngularRadius);
```

For drawing, see the [background pass](ARCHITECTURE.md#astronomical-rendering) and the [sample shading functions](samples/Divine.Window/AstronomyDemo.Surface.cs). Use the separate [F9 flight](#fly-from-space-to-the-surface) for travel down to a terrain mesh.

## Floating origin

Open the **F6** terrain viewer or start at the distant site from the engine directory.

```sh
dotnet run --project samples/Divine.Window -c Release -- --precision
```

Press **Right** once. The amber marker shows a 64 m local offset. Press **Right** again. At 128 m the marker turns mint, the local focus returns to zero and **SHIFTS** increments. The world position keeps advancing. To check for a jump, move one more chunk and press **O** to recenter without moving the camera. **P** switches sites and **R** resets the view. Each starts a new shift count.

Use one [floating origin](src/Divine.Engine/Astronomy/FloatingOrigin.cs) per local scene. Follow a world-space focus before building the camera and local transforms.

```csharp
using Divine.Engine.Astronomy;

var site = new WorldPosition(150_000_000_000, 0, 0);
var origin = new FloatingOrigin(128, site);
var marker = site + new Vector3d(130, 1, 0);
var cached = origin.ToLocal(marker);
if (origin.Follow(site + new Vector3d(128, 0, 0)) is { } shift)
    cached = shift.Rebase(cached); // (2, 1, 0)
```

Prefer rebuilding from `origin.ToLocal(marker)` when the world position is available. For a shared local rigid-body scene, apply `world.ShiftOrigin(shift.Displacement.ToVector3())` once between physics steps. See [shift limits and ownership](ARCHITECTURE.md#floating-origin).

## Double precision

Press **P** in the **F6** terrain viewer or start directly at a distance of 150 billion metres along X.

```sh
dotnet run --project samples/Divine.Window -c Release -- --precision
```

The overlay measures a 10 mm step along X, rounded to the nearest millimetre. Converting both endpoints to floats first gives **0 mm**. Subtracting them in double precision gives **10 mm** after rounding. Press **P** to switch between the two sites. The landscape should stay aligned. Use the arrows to cross chunk boundaries and **R** to return home.

Keep positions in metres and convert only the final offset for a local camera or model matrix.

```csharp
using Divine.Engine.Astronomy;

var camera = new WorldPosition(150_000_000_000, 0, 0);
var marker = camera + new Vector3d(0.01, 0, -5);
var local = marker.ToLocal(camera); // System.Numerics.Vector3
```

The [coordinate types](ARCHITECTURE.md#double-precision) work without a window. The caller chooses the reference point. Rendering and physics still use local floats.

## Preview terrain noise

Press **F4** in the [sample window](#open-the-sample-window) or start the preview directly from the repository root.

```sh
dotnet run --project samples/Divine.Window -c Release -- --noise
```

The preview starts at seed 42 with seven octaves. Each octave adds finer detail. Dark blue indicates low values and pale gold indicates high values. The contours and lighting help reveal slopes on the flat map.

| Key | Action |
| --- | --- |
| Left / Right | Previous or next seed, wrapping between 0000 and 9999 |
| Down / Up | Remove or add an octave, from 1 to 8 |
| Space | Switch between shaded relief and grayscale for the same field |
| R | Restore seed 42, seven octaves and shaded relief |
| F4 | Return to the standard sample |

Use [TerrainNoise](src/Divine.Engine/Terrain/TerrainNoise.cs) from the core library without a window. This example samples a height field and a point in a volume. It prints approximately `0.3661` and `0.2151`.

```csharp
using System;
using Divine.Engine.Terrain;

var noise = new TerrainNoise(seed: 42, frequency: 0.25, octaves: 5);
Console.WriteLine($"{noise.Sample2D(1.125, -2.5):F4}");
Console.WriteLine($"{noise.Sample3D(1.125, -2.5, 4.75):F4}");
```

Samples range from −1 to 1. Use the same seed, settings and world coordinates to reproduce a value. Lower the frequency for larger features. Raise persistence to give finer detail more weight. See [noise settings and limits](ARCHITECTURE.md#terrain-noise) and run the [noise tests](tests/Divine.Engine.Tests/TerrainNoiseTests.cs) with `dotnet test tests/Divine.Engine.Tests -c Release --filter FullyQualifiedName~TerrainNoiseTests`.

## Explore terrain chunks

Press **F5** in the [sample window](#open-the-sample-window) or start the chunk preview from the repository root.

```sh
dotnet run --project samples/Divine.Window -c Release -- --chunks
```

White brackets mark the center of the 7 × 3 window. Labels show chunk X and Z. Amber markers identify new chunks and mint markers identify reused chunks. Move right once to keep 18 chunks, generate three along the right edge and drop three from the left. Hide the grid to inspect the shared edges.

| Key | Action |
| --- | --- |
| Arrow keys | Move one chunk. Right increases X and down increases Z |
| G | Toggle boundaries, coordinates and markers |
| Space | Switch between relief and grayscale |
| R | Reset the window to the origin and restore the grid and relief |
| F5 | Return to the standard sample |

Use the [chunk grid](src/Divine.Engine/Terrain/TerrainChunkGrid.cs) to generate individual height fields or a [moving window](src/Divine.Engine/Terrain/TerrainChunkWindow.cs) to keep nearby chunks. This core library example prints `3 new, 18 kept` and `True` for the shared edge.

```csharp
using System;
using Divine.Engine.Terrain;

var noise = new TerrainNoise(42, frequency: 1.0 / 150, octaves: 7, persistence: 0.57);
var grid = new TerrainChunkGrid(noise, cellsPerSide: 128, cellSize: 1);
var window = new TerrainChunkWindow(grid, radiusX: 3, radiusZ: 1);
window.MoveTo(new ChunkCoordinate(0, 0));
var changes = window.MoveTo(grid.GetCoordinate(worldX: 128, worldZ: 0));
Console.WriteLine($"{changes.Added.Count} new, {changes.ReusedCount} kept");
var left = window.Chunks[new ChunkCoordinate(0, 0)];
var right = window.Chunks[new ChunkCoordinate(1, 0)];
Console.WriteLine(left[128, 64] == right[0, 64]);
```

Generation is synchronous. The preview displays a flat height map. See [chunk coordinates and limits](ARCHITECTURE.md#terrain-chunks) or run the [headless tests](tests/Divine.Engine.Tests/TerrainChunkTests.cs) with `dotnet test tests/Divine.Engine.Tests -c Release --filter FullyQualifiedName~TerrainChunkTests`.

## View terrain meshes

Press **F6** in the [sample window](#open-the-sample-window) or start the 3D view directly.

```sh
dotnet run --project samples/Divine.Window -c Release -- --terrain
```

The viewer keeps a 7 × 7 region around the center chunk. Move right once to reuse 42 groups of meshes and generate seven. The triangle counter compares the selected meshes with full detail for the same visible chunks.

| Control | Action |
| --- | --- |
| Left drag and mouse wheel | Orbit and zoom |
| Arrow keys | Move one chunk along X or Z |
| D | Switch between automatic and full detail |
| B | Color chunks by detail level |
| Space | Show triangle edges |
| G | Highlight chunk boundaries in amber |
| P | Toggle the [double precision](#double-precision) comparison |
| O | Recenter the [floating origin](#floating-origin) on the current terrain focus |
| R | Reset the camera, origin and overlays |
| F6 | Return to the standard sample |

Build a [terrain mesh](src/Divine.Engine/Terrain/TerrainMesh.cs) without a window. This example prints 4225 vertices and 8192 triangles.

```csharp
using System;
using Divine.Engine.Terrain;

var noise = new TerrainNoise(42, frequency: 1.0 / 82, octaves: 6, persistence: 0.54);
var grid = new TerrainChunkGrid(noise, cellsPerSide: 64);
var surface = new TerrainMesh(grid.Generate(new ChunkCoordinate(0, 0)), heightScale: 72);
Console.WriteLine(surface.Vertices.Length);
Console.WriteLine(surface.TriangleCount);
```

Use `window.CreateTerrainMesh(surface)` on the graphics thread to upload the mesh. Position it relative to a nearby origin using `surface.OriginX` and `surface.OriginZ`. Dispose the returned mesh before the graphics context closes. See [terrain mesh conventions and limits](ARCHITECTURE.md#terrain-meshes).

### Terrain level of detail

Press **B** in F6 and zoom out. Chunks switch detail as their projected size changes. The counters above the landscape show how many visible chunks use each level. Press **D** to compare the same view at full resolution, or **Space** to inspect the triangles along a boundary.

| Level | Color | Interior sample stride | Triangles per 64 × 64 chunk |
| --- | --- | --- | --- |
| Fine | Mint | 1 | 8192 |
| Mid | Amber | 2 | 2176 |
| Low | Violet | 4 | 704 |

Use the full mesh from the example above to build both variants. Each keeps every original edge sample so you can select neighboring levels independently.

```csharp
var mid = surface.CreateLod(2);
var low = surface.CreateLod(4);
Console.WriteLine($"{mid.TriangleCount} / {low.TriangleCount}");
```

The [viewer](samples/Divine.Window/TerrainDemo.cs) uploads all three meshes once per incoming chunk and groups them with [MeshLodGroup](src/Divine.Engine.Desktop/Rendering/MeshLodGroup.cs). Switching is discrete. See [terrain level selection and stitching](ARCHITECTURE.md#terrain-level-of-detail).

## Explore spherical terrain

Press **F7** in the [sample window](#open-the-sample-window) or start the planet viewer directly.

```sh
dotnet run --project samples/Divine.Window -c Release -- --sphere
```

Drag with the left mouse button to orbit and scroll to zoom. Turn on **B** and **G** to see how 96 patches wrap around six faces. Look across a face boundary, then turn off the overlays to inspect the continuous terrain.

| Key | Action |
| --- | --- |
| Left and right arrows | Generate the previous or next seed |
| A | Toggle the atmosphere |
| H | Switch between orbit and a view across the horizon |
| T | Cycle the sun through daylight, sunset and night |
| Space | Compare the terrain with a smooth sphere |
| B | Color the six cube faces |
| G | Highlight patch boundaries |
| D | Toggle full detail and automatic level selection |
| R | Restore the starting planet, daylight, camera and display settings |
| F7 | Return to the standard sample |

This headless example generates one patch, reduces its interior detail and samples the north pole. It prints 4608 and 1248 triangles followed by the pole position.

```csharp
using System;
using System.Numerics;
using Divine.Engine.Terrain;

var noise = new TerrainNoise(42, frequency: 0.042, octaves: 7, persistence: 0.56);
var planet = new SphericalTerrain(noise, radius: 100, heightScale: 6, cellsPerPatch: 48, patchesPerSide: 4);
var patch = planet.Generate(CubeFace.PositiveZ, patchX: 1, patchY: 2);
Console.WriteLine(patch.TriangleCount);
Console.WriteLine(patch.CreateLod(2).TriangleCount);
Console.WriteLine(planet.GetPosition(Vector3.UnitY));
```

Pass each patch to `window.CreateTerrainMesh` and use the same planet transform for every face. The vertices already include the curvature and terrain height. See [spherical coordinates and limits](ARCHITECTURE.md#spherical-surfaces).

### Planetary atmospheres

Start the [F7 viewer](#explore-spherical-terrain) and press **R**, **H**, then **T** for sunset over the mountains. Press **A** to compare the same view without scattering. Press **T** again to see the planet block the sunlight. The sun presets use fixed directions, so dragging around the planet changes the local time of day. In horizon mode the wheel adjusts altitude from 7 to 13 units above the reference sphere.

The [atmosphere profile](src/Divine.Engine/Rendering/PlanetAtmosphere.cs) also works without a window. This example compares the fraction of red, green and blue sunlight that reaches the base of the atmosphere at noon and at the horizon.

```csharp
using System;
using System.Numerics;
using Divine.Engine.Rendering;

var air = new PlanetAtmosphere(radius: 100, thickness: 14,
    rayleigh: new Vector3(0.028f, 0.067f, 0.16f), mie: 0.032f,
    rayleighScaleHeight: 2.45f, mieScaleHeight: 1.05f);
Console.WriteLine(air.SunTransmittance(altitude: 0, sunCosine: 1));
Console.WriteLine(air.SunTransmittance(altitude: 0, sunCosine: 0));
```

For rendering, call `window.CreateAtmosphereMap(air)` once on the graphics thread. Include `AtmosphereMap.FragmentSource` in your GLSL fragment shader, call `divineAtmosphere` and bind the map with `map.Bind(program)` before drawing. Dispose the map before the graphics context closes. See [shader inputs and limitations](ARCHITECTURE.md#planetary-atmospheres).

## Water

Press **F8** or launch the ocean directly. Use `--splash` in place of `--water` to start at the ball drop.

```powershell
dotnet run --project samples/Divine.Window -c Release -- --water
```

Press **H** for the coast, then **Up** a few times to flood low ground. Press **L** for the local view and **Space** to drop the ball. Press **P** to inspect the particles. Watch the count rise from 980 to at most 1,316 as smaller, lighter blue particles form near the impact. Drop the ball again while the water is moving to see a different splash.

| Control | Action |
| --- | --- |
| Drag / wheel | Orbit / zoom |
| H / T | Switch orbit and horizon / cycle sunlight on the planet |
| Up / Down | Raise / lower the ocean by 0.25 units per press |
| L | Switch between the planet and a separate local test volume |
| Space / P in local view | Release the sphere from rest / toggle particle inspection |
| Enter / N | Pause or resume / advance one 5 ms step and pause |
| R / F8 | Reset the current scene and clock / exit water |

### Local water physics

The [ocean shader](src/Divine.Engine.Desktop/Rendering/OceanShader.cs) runs in both views. Only the close-up runs the [position-based fluid solver](src/Divine.Engine.Physics/PositionBasedFluid.cs). The 320 kg sphere falls from rest. Its submerged volume determines buoyancy, and drag depends on the surrounding current. The original [SPH solver](src/Divine.Engine.Physics/SphFluid.cs) remains available.

The example below runs without graphics. Advance the rigid world first, then the fluid, then the optional [spray](src/Divine.Engine.Physics/FluidSpray.cs). Read the particle spans after each step because refinement can change their length. Multiply each volume fraction by the cube of the initial spacing to get cubic meters.

```csharp
using System.Numerics;
using Divine.Engine.Physics;

var dt = TimeSpan.FromMilliseconds(5);
var fluid = new PositionBasedFluid(14, 5, 14, 0.22f, dt, refinementBudget: 48);
var spray = new FluidSpray(fluid, 384);
using var world = new PhysicsWorld(dt) { Gravity = -9.81f * Vector3.UnitY };
world.CreateKinematicBody(new Vector3(0, -1.3f, 0), new BoxShape(5, 0.4f, 5));
var ball = world.CreateDynamicBody(320, new SphereShape(0.65f), new Vector3(0, 2, 0));
for (int tick = 0; tick < 200; tick++)
{
    world.Step();
    fluid.Step(ball);
    spray.Step();
}
Console.WriteLine(ball.Position);
```

To [benchmark](samples/Divine.Window/WaterBenchmark.cs) the waves, surface reconstruction and physics together, build Release and run the following command. Leave the window at 1280 × 720 until it closes. Results go to standard error and the sample session log. See [measurements](DEVELOPMENT.md#verification-and-limitations) and [model limits](ARCHITECTURE.md#water).

```powershell
dotnet samples/Divine.Window/bin/Release/net10.0/Divine.Window.dll --benchmark-water
```

## Fly from space to the surface

Press **F9** or start a flight directly.

```powershell
dotnet run --project samples/Divine.Window -c Release -- --flight
```

The camera descends for about 12 seconds, tilting toward the horizon as it approaches the coast. It stops 64 cm above the higher of the terrain and the maximum wave height. Hold **Up** to cross the shoreline, drag to look around and press **T** for sunset. Press **Space** to fly back to orbit from your current location.

| Control | Action |
| --- | --- |
| Space | Pause or resume automatic travel. At either end, fly the other way |
| V | Reverse the flight immediately |
| W / S or wheel | Take manual control of descent / ascent |
| Arrows | Steer across the planet at the current stage of the flight |
| Left drag | Orbit in space or look around near the ground |
| T | Cycle day, sunset and night |
| R | Reset to the starting orbit and wait |
| F9 | Return to the standard sample |

The altitude readout shows radial clearance above the terrain or wave envelope. The ocean continues moving when camera travel is paused. F9 uses the same spherical terrain from orbit to the ground. The [F8 particle demonstration](#local-water-physics) stays separate.

Use [PlanetApproach](src/Divine.Engine/Rendering/PlanetApproach.cs) without a window to sample the route. Supply a destination direction and a heading that has a component tangent to the planet. Decrease progress to retrace the same path.

```csharp
using System.Numerics;
using Divine.Engine.Rendering;
using Divine.Engine.Terrain;

var terrain = new SphericalTerrain(new TerrainNoise(42, 0.042, 7, persistence: 0.56), 100, 6, 48, 4);
var flight = new PlanetApproach(terrain, orbitRadius: 366, minimumClearance: 0.64f, waterEnvelope: 100.7f);
var view = flight.Sample(0.5f, Vector3.UnitZ, Vector3.UnitY);
var camera = new PerspectiveCamera(50, 0.05f, 850);
camera.LookAt(view.Position, view.Position + view.Forward, view.Up);
Console.WriteLine(view.Clearance);
```

See [flight geometry and limits](ARCHITECTURE.md#space-to-surface-transitions) for how the camera follows the rendered terrain.

## Run headless physics

Run the [physics integration tests](tests/Divine.Engine.Tests/PhysicsWorldTests.cs) from the engine root. They check motion, a two-sphere impact and world lifetime without opening a window.

```sh
dotnet test tests/Divine.Engine.Tests -c Release --filter FullyQualifiedName~PhysicsWorldTests
```

In a .NET 10 console project, reference [Divine.Engine.Physics](src/Divine.Engine.Physics/Divine.Engine.Physics.csproj). NuGet restores BepuPhysics automatically. This example advances an empty world by one simulated second and prints `100`.

```csharp
using System;
using Divine.Engine.Physics;

using var world = new PhysicsWorld(TimeSpan.FromMilliseconds(10));
for (int i = 0; i < 100; i++)
    world.Step();
Console.WriteLine(world.StepCount);
```

Choose a positive interval when creating the world. Call `Step()` once per simulation tick on the owning thread. Pause by skipping calls. The [physics world](ARCHITECTURE.md#physics-world) has no connection to rendering or camera updates.

## Move rigid bodies

This example uses the same physics project. A linear impulse of 8 on a body of mass 2 gives it a speed of 4 units per second. After four quarter-second steps the program prints `4`.

```csharp
using System;
using System.Numerics;
using Divine.Engine.Physics;

using var world = new PhysicsWorld(TimeSpan.FromMilliseconds(250));
var body = world.CreateDynamicBody(mass: 2, momentOfInertia: 1);
body.ApplyLinearImpulse(8 * Vector3.UnitX);
for (int i = 0; i < 4; i++)
    world.Step();
Console.WriteLine(body.Position.X);
world.RemoveBody(body);
```

Use `world.CreateKinematicBody()` for prescribed motion. Set `LinearVelocity` and `AngularVelocity` directly. Both body types expose writable `Position` and `Orientation`. Bodies created without a shape pass through other bodies. See [rigid body behavior](ARCHITECTURE.md#rigid-bodies) and run the [eight tests](tests/Divine.Engine.Tests/RigidBodyTests.cs) with the following command.

```sh
dotnet test tests/Divine.Engine.Tests -c Release --filter FullyQualifiedName~RigidBodyTests
```

## Use collision shapes

Pass a [shape](src/Divine.Engine.Physics/CollisionShape.cs) when creating a body. This headless example sends a ball toward a stationary box whose top is at Y = 0. [Gravity](#apply-gravity) defaults to zero, so the example sets the velocity directly. The lowest height of the ball's center should be close to its radius of 0.5.

```csharp
using System;
using System.Numerics;
using Divine.Engine.Physics;

using var world = new PhysicsWorld(TimeSpan.FromMilliseconds(10));
world.CreateKinematicBody(new Vector3(0, -0.5f, 0), new BoxShape(8, 1, 8));
var ball = world.CreateDynamicBody(1, new SphereShape(0.5f), new Vector3(0, 3, 0));
ball.LinearVelocity = -2 * Vector3.UnitY;
float lowest = ball.Position.Y;
for (int i = 0; i < 175; i++)
{
    world.Step();
    lowest = MathF.Min(lowest, ball.Position.Y);
}
Console.WriteLine(lowest);
```

| Shape | Dimensions in local coordinates |
| --- | --- |
| `SphereShape(radius)` | Distance from center to surface |
| `BoxShape(width, height, depth)` | Full lengths along X, Y and Z |
| `CapsuleShape(radius, segmentLength)` | Y-axis segment between the rounded ends' centers. Total height is the segment length plus two radii |
| `CylinderShape(radius, height)` | Full height along Y |

Reuse a shape across bodies and worlds. Dynamic bodies derive inertia from shape and mass. Kinematic bodies follow their assigned velocities. For a collision to affect motion, both bodies need shapes and at least one must be dynamic. Run the [shape tests](tests/Divine.Engine.Tests/CollisionShapeTests.cs) from the engine root.

```sh
dotnet test tests/Divine.Engine.Tests -c Release --filter FullyQualifiedName~CollisionShapeTests
```

## Read physics contacts

Read `world.Contacts` and `world.ContactEvents` after each `Step()`. This example starts two unit spheres exactly touching, steps twice, then moves one away. It prints `Began`, `Persisted` and `Ended` on separate lines.

```csharp
using System;
using System.Numerics;
using Divine.Engine.Physics;

using var world = new PhysicsWorld(TimeSpan.FromMilliseconds(10));
var shape = new SphereShape(1);
world.CreateKinematicBody(Vector3.Zero, shape);
var ball = world.CreateDynamicBody(1, shape, 2 * Vector3.UnitX);
for (int i = 0; i < 3; i++)
{
    if (i == 2)
        ball.Position = 4 * Vector3.UnitX;
    world.Step();
    foreach (var change in world.ContactEvents)
        Console.WriteLine(change.Phase);
}
```

`Contacts` gives every touching point with both bodies, world position, normal from `BodyA` toward `BodyB` and penetration depth. `ContactEvents` gives one event per pair even when a box touches a surface at several points. Its `Contact` holds the deepest point, using the last known point when contact ends.

Both lists are read-only views. Copy them with `ToArray()` to keep a step's results. A removed body can still appear in an end event. Check `IsAlive` before reading its current pose. See [contact timing](ARCHITECTURE.md#physics-contacts) and run the [contact tests](tests/Divine.Engine.Tests/PhysicsContactTests.cs) from the engine root.

```sh
dotnet test tests/Divine.Engine.Tests -c Release --filter FullyQualifiedName~PhysicsContactTests
```

## Cast physics rays

Use `Raycast` for the nearest hit or `RaycastAll` for every hit in distance order. This example casts along positive X. It prints `2` for the sphere's near surface and `6` for the box when the sphere is ignored.

```csharp
using System;
using System.Numerics;
using Divine.Engine.Physics;

using var world = new PhysicsWorld(TimeSpan.FromMilliseconds(10));
var ball = world.CreateDynamicBody(1, new SphereShape(1), 3 * Vector3.UnitX);
world.CreateKinematicBody(7 * Vector3.UnitX, new BoxShape(2, 2, 2));
if (world.Raycast(Vector3.Zero, Vector3.UnitX, 10, out var nearest))
    Console.WriteLine(nearest.Distance);
foreach (var hit in world.RaycastAll(Vector3.Zero, Vector3.UnitX, 10, ignore: ball))
    Console.WriteLine(hit.Distance);
```

Use a nonzero direction and a positive maximum distance in world units. The world normalizes the direction. Each [hit](src/Divine.Engine.Physics/RaycastHit.cs) includes the body, distance, world position and outward normal. A hit at the ray origin has a zero normal. Neither query advances time. See [raycast behavior](ARCHITECTURE.md#raycasts) and run the [tests](tests/Divine.Engine.Tests/RaycastTests.cs) from the engine root.

```sh
dotnet test tests/Divine.Engine.Tests -c Release --filter FullyQualifiedName~RaycastTests
```

## Connect rigid bodies

Use the [physics library](src/Divine.Engine.Physics/Divine.Engine.Physics.csproj) to join two distinct bodies in the same world. At least one must be dynamic. This example starts a body four units from a stationary pivot. After 60 steps the distance is approximately two units.

```csharp
using System;
using System.Numerics;
using Divine.Engine.Physics;

using var world = new PhysicsWorld(TimeSpan.FromMilliseconds(10));
var pivot = world.CreateKinematicBody();
var weight = world.CreateDynamicBody(1, 1, 4 * Vector3.UnitX);
var link = world.CreateDistanceConstraint(pivot, weight, distance: 2);
for (int i = 0; i < 60; i++)
    world.Step();
Console.WriteLine(Vector3.Distance(pivot.Position, weight.Position));
world.RemoveConstraint(link);
```

| Method on `PhysicsWorld` | Motion |
| --- | --- |
| `CreateDistanceConstraint(a, b, distance)` | Maintains a target distance between centers |
| `CreateDistanceLimit(a, b, minimum, maximum)` | Allows slack within a range. Use zero minimum for a tether |
| `CreateBallSocket(a, b, anchor)` | Holds the anchor together while allowing rotation in any direction |
| `CreateHinge(a, b, anchor, axis)` | Allows rotation around a single axis through the anchor |
| `CreateWeld(a, b)` | Preserves the current relative position and orientation |

Supply anchors and hinge axes in world coordinates. Removing either body also removes its joints. Check `link.IsAlive` before using a stored joint. Connected bodies with shapes can still collide. See [constraint behavior](ARCHITECTURE.md#physics-constraints) and run the [joint tests](tests/Divine.Engine.Tests/PhysicsConstraintTests.cs) from the engine root.

```sh
dotnet test tests/Divine.Engine.Tests -c Release --filter FullyQualifiedName~PhysicsConstraintTests
```

## Apply gravity

Set `PhysicsWorld.Gravity` to an acceleration in world units per second squared. Each world starts with zero gravity. This [physics library](src/Divine.Engine.Physics/Divine.Engine.Physics.csproj) example uses meters and drops a ball from rest. Its center is about 1.75 meters high after half a second and rests 0.50 meters above the floor after two seconds.

```csharp
using System;
using System.Numerics;
using Divine.Engine.Physics;

using var world = new PhysicsWorld(TimeSpan.FromMilliseconds(10))
{
    Gravity = new Vector3(0, -9.81f, 0)
};
world.CreateKinematicBody(new Vector3(0, -0.5f, 0), new BoxShape(8, 1, 8));
var ball = world.CreateDynamicBody(1, new SphereShape(0.5f), new Vector3(0, 3, 0));
for (int step = 1; step <= 200; step++)
{
    world.Step();
    if (step is 50 or 200)
        Console.WriteLine($"{ball.Position.Y:F2}");
}
```

Changing gravity wakes resting bodies and takes effect on the next step. Set `world.Gravity = Vector3.Zero` to stop acceleration while keeping the current velocity. All dynamic bodies receive the same acceleration. Kinematic bodies follow their assigned velocities. See [gravity behavior](ARCHITECTURE.md#gravity) or run the [gravity tests](tests/Divine.Engine.Tests/GravityTests.cs) from the engine root.

```sh
dotnet test tests/Divine.Engine.Tests -c Release --filter FullyQualifiedName~GravityTests
```

## Inspect physics

Press **F3** in the [sample window](#open-the-sample-window) or start the physics view directly from the repository root.

```sh
dotnet run --project samples/Divine.Window -c Release -- --physics
```

Watch a double pendulum swing as boxes, a ball, a cylinder and a capsule land. The counters show simulation steps, live bodies, joints and contact points. Mint outlines indicate awake dynamic bodies, blue indicates kinematic bodies and gray indicates sleeping dynamic bodies.

| Key | Action |
| --- | --- |
| Space | Pause or resume |
| N | Advance one 10 ms step and stay paused |
| R | Reset the scene, keeping the current pause state |
| Left / Right | Orbit in 15° increments, including while paused |
| V | Toggle lime velocity arrows representing 0.1 seconds of travel |
| J | Toggle amber lines between connected body centers |
| C | Toggle coral contact points and normal arrows |
| F3 | Switch between the physics view and the previous sample view |

To inspect your own world, reuse a list and call [CollectDebugLines](src/Divine.Engine.Physics/PhysicsWorld.Debug.cs) on the simulation thread. Each call replaces the contents. The returned values remain usable after the world changes. No graphics context is required.

```csharp
var lines = new List<PhysicsDebugLine>();
world.CollectDebugLines(lines, PhysicsDebugLayer.Bodies | PhysicsDebugLayer.Contact);
foreach (var line in lines)
    Console.WriteLine($"{line.Layer}  {line.Start} -> {line.End}");
```

See [physics debugging](ARCHITECTURE.md#physics-debugging) for conventions and run the [headless tests](tests/Divine.Engine.Tests/PhysicsDebugTests.cs) with `dotnet test tests/Divine.Engine.Tests -c Release --filter FullyQualifiedName~PhysicsDebugTests`.

## Run ECS benchmarks

From the engine root, run the [headless benchmark project](benchmarks/Divine.Engine.Benchmarks/Divine.Engine.Benchmarks.csproj) in Release without a debugger.

```sh
dotnet run --project benchmarks/Divine.Engine.Benchmarks -c Release
```

The full run measures time and managed allocations for 24 cases. Find the CSV, Markdown and HTML reports in `BenchmarkDotNet.Artifacts/results/`. Append `-- --filter "*ScheduledStep*"` to measure just the movement and reporting systems, or `-- --verify` to check the workloads without timing them. See the [baseline and workload definitions](BENCHMARKS.md) for entity counts and interpretation.

## Use entity IDs

Create an [EntityRegistry](src/Divine.Engine/Ecs/EntityRegistry.cs) from `Divine.Engine.Ecs` for each independent set of entities. Call `Create()` to get an [EntityId](src/Divine.Engine/Ecs/EntityId.cs). Keep the entire ID when you store a reference or use a dictionary key. Check `IsAlive(id)` before acting on an old reference. Call `Destroy(id)` to release the slot. `Count` reports how many IDs are live.

For example, a deleted object might have used slot 12 at generation 1. Its replacement can reuse slot 12 at generation 2. Passing the first ID to `Destroy` returns false and leaves the replacement alive. IDs from another registry and `EntityId.None` also fail this check.

Use one owning thread per registry. IDs are local to the running registry. Use [ECS snapshots](#save-and-load-ecs-data) to preserve links between entities across loads. The [entity registry tests](tests/Divine.Engine.Tests/EntityRegistryTests.cs) show the API in use. Run just those tests with `dotnet test Divine.Engine.slnx -c Release --filter FullyQualifiedName~EntityRegistryTests`.

## Store entity components

A component holds one kind of data about an entity. Define a C# struct for each kind, such as position or velocity. Call `registry.Components<T>()` with that type to get its [component store](src/Divine.Engine/Ecs/ComponentStore.cs). Each registry keeps a single store per type. An entity can have one position, one velocity, both or neither.

| Operation | Behavior |
| --- | --- |
| `Add(id, value)` | Attaches the component. A duplicate throws `InvalidOperationException` and preserves the original. |
| `Set(id, value)` | Adds or replaces the component. |
| `Has(id)` | Checks whether the entity has this type. |
| `TryGet(id, out value)` | Returns true and a copy when present. Returns false and the default value when missing. |
| `Get(id)` | Returns a copy or throws `KeyNotFoundException` when missing. |
| `Remove(id)` | Detaches this type and returns whether it existed. The entity stays alive. |
| `Count` | Counts entities with this type in this registry. |

Use `Set` to write back an edited copy. A component containing zeroes can still be present, so use the result of `TryGet` to check. Invalid IDs behave like missing components for reads and removal. Both writes reject invalid IDs with `ArgumentException`. Destroying an entity removes its components before its slot can be reused.

See the [component tests](tests/Divine.Engine.Tests/ComponentStoreTests.cs) for complete examples. Run them with `dotnet test Divine.Engine.slnx -c Release --filter FullyQualifiedName~ComponentStoreTests`.

## Query entities by component

Use `registry.Query<Position>()` to find live entities with positions. Require a second component with `registry.Query<Position, Velocity>()`. Chain `.With<T>()` to require more types and `.Without<T>()` to exclude a type. Each [query](src/Divine.Engine/Ecs/EntityQuery.cs) belongs to one registry. Refining a filter leaves the original unchanged.

Keep the query and use `foreach` to get the current matches each time. Use `query.Matches(id)` for a single ID. Results have no guaranteed order. Replacing an existing component value inside the loop is safe. Adding or removing a required or excluded component anywhere in that registry invalidates the iterator on its next move.

To destroy matches or change which entities qualify, take a snapshot first with LINQ. For example, `foreach (var id in query.ToArray()) registry.Destroy(id);` copies the matching IDs before the first deletion. See the [query tests](tests/Divine.Engine.Tests/EntityQueryTests.cs) for more examples.

## Run ECS systems

Implement [IEcsSystem](src/Divine.Engine/Ecs/SystemGroup.cs) on a class and register the instance with `registry.Systems.Add`. Call `Update` on the registry's owning thread with the simulation time to advance. Each call runs the systems once. By default they run in registration order.

### Schedule systems

Use `AddDependency(report, movement)` when the report needs the position **after** movement. Register both instances first. If several systems are ready, the earliest registered one runs next.

This console example registers the report first. The dependency makes movement run first, so the report prints `12` on the first update and `12` again after the entity is paused. The example needs only a reference to the core library.

```csharp
using System;
using Divine.Engine.Ecs;

var registry = new EntityRegistry();
var id = registry.Create();
var report = new ReportSystem(id);
var movement = new MoveSystem();
registry.Systems.Add(report);
registry.Systems.Add(movement);
registry.Systems.AddDependency(report, movement);
registry.Components<Position>().Add(id, new Position(10));
registry.Components<Velocity>().Add(id, new Velocity(8));

try
{
    registry.Systems.Initialize();
    registry.Systems.Update(TimeSpan.FromMilliseconds(250));
    registry.Components<Paused>().Add(id, default);
    registry.Systems.Update(TimeSpan.FromSeconds(1));
}
finally
{
    registry.Systems.Shutdown();
}

readonly record struct Position(double X);
readonly record struct Velocity(double X);
readonly record struct Paused;

sealed class ReportSystem(EntityId id) : IEcsSystem
{
    public void Update(EntityRegistry registry, TimeSpan deltaTime) =>
        Console.WriteLine(registry.Components<Position>().Get(id).X);
}

sealed class MoveSystem : IEcsSystemLifecycle
{
    private EntityQuery? _moving;

    public void Initialize(EntityRegistry registry) =>
        _moving = registry.Query<Position, Velocity>().Without<Paused>();

    public void Update(EntityRegistry registry, TimeSpan deltaTime)
    {
        var positions = registry.Components<Position>();
        var velocities = registry.Components<Velocity>();
        foreach (var id in _moving!)
        {
            double distance = velocities.Get(id).X * deltaTime.TotalSeconds;
            positions.Set(id, new Position(positions.Get(id).X + distance));
        }
    }

    public void Shutdown(EntityRegistry registry) => _moving = null;
}
```

Call `RemoveDependency(report, movement)` to drop that rule after shutdown. Removing a system clears every rule involving it. Adding a duplicate rule returns false. A circular dependency throws `InvalidOperationException` and leaves the previous schedule intact. See the [scheduling tests](tests/Divine.Engine.Tests/SystemSchedulingTests.cs) for examples with multiple prerequisites.

Passing zero still runs each system, so skip the call to pause the whole group. If a system throws, the remaining systems skip that update and earlier writes remain in place. See the [system tests](tests/Divine.Engine.Tests/SystemGroupTests.cs) for failure recovery and registration examples.

### Manage the ECS lifecycle

Implement `IEcsSystemLifecycle` for systems that need setup and cleanup. The movement system above creates a query during startup and releases its reference at shutdown. The report only needs `IEcsSystem`.

- Call `registry.Systems.Initialize()` after registering systems and dependencies. If the group contains lifecycle hooks, the first valid `Update` also starts it automatically.
- Call `Shutdown()` in a `finally` block or in `EngineApplication.OnShutdown`. Cleanup runs in reverse order. A failing initializer also receives cleanup, so handle partially acquired resources.
- While `IsInitialized` is true, the schedule is fixed. Shut down before editing it. The next lifetime keeps the same registry, entities and components. Groups with only update callbacks can still be edited between updates unless you explicitly initialize them.

The [lifecycle tests](tests/Divine.Engine.Tests/SystemLifecycleTests.cs) cover startup failures, restarts and the application host. Run them with `dotnet test Divine.Engine.slnx -c Release --filter FullyQualifiedName~SystemLifecycleTests`.

## Save and load ECS data

Give each component type a stable, case-sensitive name with [EntityRegistrySerializer](src/Divine.Engine/Ecs/EntityRegistrySerializer.cs). Save between updates on the registry's owning thread. This console example loads a moon and follows its parent reference to print `Planet`.

```csharp
using System;
using System.IO;
using System.Linq;
using Divine.Engine.Ecs;

var serializer = new EntityRegistrySerializer()
    .Register<Label>("label")
    .Register<Parent>("parent");
var world = new EntityRegistry();
var moon = world.Create();
var planet = world.Create();
world.Components<Label>().Add(planet, new Label("Planet"));
world.Components<Parent>().Add(moon, new Parent(planet));

using var snapshot = new MemoryStream();
serializer.Serialize(world, snapshot);
snapshot.Position = 0;
var loaded = serializer.Deserialize(snapshot);
var loadedMoon = loaded.Query<Parent>().Single();
var loadedPlanet = loaded.Components<Parent>().Get(loadedMoon).Target;
Console.WriteLine(loaded.Components<Label>().Get(loadedPlanet).Text);

readonly record struct Label(string Text);
readonly record struct Parent(EntityId Target);
```

For files, use `serializer.Save(world, "world.json")` and `var loaded = serializer.Load("world.json")`. Save writes and flushes a temporary file before replacing the destination. The stream methods leave the stream open. A failed stream write can leave partial output.

Each load creates a fresh registry. Recreate systems, schedules and queries against it. Old IDs remain bound to the old registry. A snapshot includes live entities without components and remaps `EntityId` references inside components. Stale or foreign references and unregistered populated component types fail the save.

Use structs that round-trip with System.Text.Json, such as the records above. Test your own component contracts before relying on them. See the [format and limits](ARCHITECTURE.md#ecs-snapshots) and [round-trip tests](tests/Divine.Engine.Tests/EntityRegistrySerializerTests.cs).

## Open the sample window

With the .NET 10 SDK and an OpenGL 3.3 core-capable driver, run this from the repository root.

```sh
dotnet run --project samples/Divine.Window --configuration Release
```

In Visual Studio, right-click **Divine.Window** in Solution Explorer, choose **Set as Startup Project**, then press **Ctrl+F5**.

Press **F3** to [inspect physics](#inspect-physics), **F4** to [preview terrain noise](#preview-terrain-noise), **F5** to [explore terrain chunks](#explore-terrain-chunks), **F6** to [view terrain meshes](#view-terrain-meshes), **F7** to [explore spherical terrain](#explore-spherical-terrain), **F8** for [water](#water), **F9** to [fly to the surface](#fly-from-space-to-the-surface) or **F10** for [astronomical rendering](#astronomical-rendering). Press the same key again to return.

The [sample](samples/Divine.Window/Program.cs) opens by default in a resizable **Divine Engine** window with a 1280 × 720 client area. Look for a triangle with a cyan tip and blue and pink corners on a dark navy background. Resize the window from landscape to portrait. The triangle should keep its shape. Press **M** to see a faceted blue and purple gem. Press **T** to toggle the sunset texture. Press **M** again to restore the triangle with the same texture setting. Minimize and restore the window, then use the title bar's close button. The process should exit cleanly.

After about half a second, the title shows measured FPS, the last frame interval in milliseconds and the active mode. Press **F2** to cycle through **VSync → 60 FPS → 144 FPS → uncapped → VSync**. Give each mode half a second to collect a fresh sample. A cap sets a maximum. Display drivers, load and timer precision can lower the actual rate.

## Try the perspective camera

Press **C** in [Divine.Window](samples/Divine.Window/Program.cs) to see a sunset cube above a grid. Drag with the left mouse button or hold the arrow keys to orbit. Zoom with the wheel or hold **W** to move closer and **S** to move away. Press **T** to inspect the solid faces and **R** to reset the camera. Press **C** again to restore the previous 2D view.

The [camera demo](samples/Divine.Window/CameraDemo.cs) uses a 48° vertical field of view. Resize the window and watch the horizontal view expand or contract while the cube keeps its proportions. The grid stays behind the cube where the two overlap.

For your own scene, enable `window.DepthTestingEnabled`, construct a `PerspectiveCamera` and call `LookAt` with the eye, target and up vector. During rendering, pass the framebuffer width divided by its height as a floating-point ratio to `GetViewProjection`. Upload the result with `ShaderProgram.SetMatrix4`. See [camera conventions](ARCHITECTURE.md#perspective-camera) for matrix order and clipping.

## Try the lights

Press **C** for the cube, **T** for solid faces and **L** to enable lighting. The small orange and blue cubes mark the point lights. Watch the warm and cool patches on the floor and cube as you press **P** to start or pause their orbit. Press **T** again to try the textured materials. **R** resets the camera and stops the lamps at their starting positions. **L** restores the original unlit view.

To use lighting on a mesh, supply a fourth `MeshVertex` argument for the surface normal. Pass position and normal in world space to the fragment shader. Insert `Lighting.FragmentSource` after the version directive, multiply the surface color by the result of `divineLight` in linear space and call `ShaderProgram.SetLights` before drawing. The [full demo](samples/Divine.Window/CameraDemo.cs) shows how the lighting and material controls work together. See the [lighting conventions](ARCHITECTURE.md#lights) for details.

## Try the shadows

In [Divine.Window](samples/Divine.Window/CameraDemo.cs), press **C** for 3D and **L** for lighting. Shadows start enabled when lighting is on. Press **H** to compare the same view with and without shadows. The cube blocks sunlight on the floor, but the blue lamp still lights part of that shadow. Press **P** to move the sun and lamps together. **R** resets their positions and the camera.

1. Insert `ShadowMap.FragmentSource` between the GLSL version directive and `Lighting.FragmentSource`, with a newline between each part. Keep calling `divineLight` in the fragment shader.
2. On the window thread, allocate a map with `window.CreateShadowMap(resolution, pointLightCapacity)`. The sample uses 512 pixels per side and two point lights.
3. For each opaque object that blocks light, supply a `ShadowCaster` with its mesh and model matrix. Pass the casters, coverage center, radius, sun and point lights to `map.Render` whenever the scene geometry or lights change.
4. Before drawing, call `program.SetShadowedLights(ambient, map)` for shadows or `program.SetLights` for direct lighting alone. Call one of these before the first draw so the depth and material samplers use separate units.
5. Dispose the map during graphics shutdown. See [shadow map conventions](ARCHITECTURE.md#shadows) for coverage, filtering and limits.

## Try frustum culling

Press **C** then **V** to open the [441-tower scene](samples/Divine.Window/CullingDemo.cs). The title shows how many towers the sample submitted for drawing. Hold the camera still and press **F**. The count changes while the picture stays the same. Orbit, zoom or resize to change which towers fit the view. Press **V** again to return to the cube.

For a mesh transformed by a single matrix, pass the shader, uniform name and `model * view * projection` to `mesh.DrawIfVisible`. It returns true when it submits a draw. If your object also needs material changes or other uniforms, test `mesh.Bounds.IntersectsFrustum` first and only set those values and call `mesh.Draw()` when the test passes. See [bounds and clipping](ARCHITECTURE.md#frustum-culling) for limitations.

## Try instancing

Press **C** then **V**. The [tower scene](samples/Divine.Window/CullingDemo.cs) starts with instancing and culling on. Press **I** to switch between one draw for the whole batch and one draw per tower. Press **F** to include all 441 towers or just those in view. The window title shows the number of submitted towers out of 441 and the number of draw calls compared with drawing each submitted tower separately.

To batch copies of one mesh, use a vertex shader with a `mat4` input starting at location 4 and optional `vec4` data at location 8. Bind the shader and material once. Fill a reusable `MeshInstance[]` with transforms and any extra per-copy values such as tint. Pass the array and the number of populated entries to `mesh.DrawInstanced`. Keep separate batches for different meshes or materials. See [instance layout and ownership](ARCHITECTURE.md#instancing).

## Try level of detail

Press **C** then **G** to open the [globe demo](samples/Divine.Window/LodDemo.cs). Use **S** to pull away and **W** to fly closer, or scroll the wheel. Drag to orbit. Press **B** to color each object by mesh detail. Mint means fine, amber means medium and violet means coarse. Press **D** to compare automatic selection with full detail, **R** to reset the camera and **G** to return to the cube.

Press **P** in the globe view to start or pause an automatic descent. From the default orbit the camera flies through clouds, tilts toward the horizon above hills and water, then looks down into an illustrated cutaway toward the core. **W**, **S** or the wheel take over manual travel. Hold **S** to fly back out or press **R** to return to the initial orbit. The surface uses a local procedural terrain patch. The interior illustrates depth and has no collision or geological simulation.

In orbit the title compares the triangles submitted this frame with the full-detail count for the same objects after culling. Each nonempty detail level uses one instanced draw. For example, with 94 objects in the starting view at 1344 × 768, three draws submit 37,632 triangles. Forcing all 94 to full detail takes one draw and 848,256 triangles.

To use [level of detail](ARCHITECTURE.md#mesh-level-of-detail) in your own scene, supply matching meshes from finest to coarsest to `MeshLodGroup` and give `LodSelector` one descending pixel threshold per transition. Pass the object transform through projection, the framebuffer width and height, and the previous selection to `Select`. Skip a result of −1. Otherwise use that index to select a mesh or add the object to its instance batch. Keep a separate previous selection per camera and object.

## Use a shader program

The [triangle renderer](samples/Divine.Window/TriangleRenderer.cs) contains both GLSL 330 sources and a complete draw call. Subscribe to the following events before calling `WindowApplication.Run()`.

1. In `GraphicsInitialized`, call `window.CreateShaderProgram(vertexSource, fragmentSource)`. Compilation and link failures include the stage and the driver's diagnostic in the exception.
2. In `Rendering(width, height)`, call `program.Use()` before drawing. The sample calls `program.SetFloat("aspect", (float)width / height)`, which binds the program and updates the uniform in one step. The dimensions are in framebuffer pixels.
3. In `GraphicsShutdown`, dispose the program and other graphics resources. Allow for partial initialization when a shader fails.

Keep all three operations on the window thread. See the [shader lifetime rules](ARCHITECTURE.md#shader-programs) for details.

## Draw an indexed mesh

The [sample renderer](samples/Divine.Window/TriangleRenderer.cs) uploads both shapes once and switches between them without rebuilding the buffers. The gem shares ten vertices across eleven triangles.

1. In `GraphicsInitialized`, call `window.CreateMesh(vertices, indices)` with a `MeshVertex[]` and a `uint[]`. Each vertex contains two `System.Numerics.Vector3` values for position and RGB color. Use finite components and colors in the 0–1 range for the sample shader.
2. Supply three zero-based indices per triangle. For a quad with four corners in counterclockwise order, the triangles can use corners 0, 1, 2 and 0, 2, 3. The arrays can be reused after upload.
3. In `Rendering`, bind a shader with a `vec3` position at location 0 and a `vec3` color at location 1. Call `mesh.Draw()` after setting uniforms. The mesh remains bound until you draw another mesh, bind a different vertex array or dispose it.
4. Dispose each mesh during `GraphicsShutdown` on the window thread. See the [mesh lifetime rules](ARCHITECTURE.md#indexed-meshes).

## Draw a texture

Press **T** in the sample to see the [sunset](samples/Divine.Window/Sunset.png). The sun should sit above its reflection on both shapes. Press **T** again to return to the original colors.

1. During `GraphicsInitialized`, pass a readable, seekable stream containing a trusted PNG to `window.LoadTexture2D(stream)`. Close the stream after loading. For generated pixels use `window.CreateTexture2D(width, height, rgba)` with four bytes per pixel, starting at the top left. Both calls default to linear filtering. Pass `TextureFilter.Nearest` for crisp pixel art.
2. Supply a third `MeshVertex` argument of type `System.Numerics.Vector2`. These UV coordinates run from (0, 0) at the top left to (1, 1) at the bottom right. The two-argument constructor defaults to (0, 0).
3. Pass the `vec2` at location 2 through the vertex shader and sample the texture in the fragment shader. The sample uses [materials](#switch-materials) to bind a texture and tint. Custom shaders can bind their own sampler by name with `ShaderProgram.SetTexture`.
4. Dispose the texture during `GraphicsShutdown`. See the [complete renderer](samples/Divine.Window/TriangleRenderer.cs) and [texture lifetime rules](ARCHITECTURE.md#textures).

## Switch materials

Press **C** to enter the cube view. Use the top row of the keyboard to change the surface while keeping the same mesh and camera angle.

| Key | Surface | Solid version |
| --- | --- | --- |
| **1** | [Sunset](samples/Divine.Window/Sunset.png) | White |
| **2** | [Lagoon](samples/Divine.Window/Lagoon.png) | Turquoise |
| **3** | [Magma](samples/Divine.Window/Magma.png) | Orange |

Press **T** to switch between patterned and solid versions. Press **C** again to restore the triangle or gem. The 2D and 3D selections are independent.

Create a [Material](src/Divine.Engine.Desktop/Rendering/Material.cs) with an RGBA multiplier (`System.Numerics.Vector4`) and an optional `Texture2D`. Use `Vector4.One` to preserve the texture colors. Call `program.SetMaterial(material)` before drawing. The material can be shared across meshes and compatible programs. Keep the texture alive while using it, then dispose it once during graphics shutdown.

See the [shader requirements](ARCHITECTURE.md#materials) and [full 3D sample](samples/Divine.Window/CameraDemo.cs).

## Configure the sample

Close the sample normally once to create `%LOCALAPPDATA%\Divine.Engine\window.json` on Windows. Linux uses `$XDG_DATA_HOME/Divine.Engine/window.json`, normally under `~/.local/share`. Edit the file with the sample closed, then launch it again.

```json
{
  "title": "Divine Engine",
  "width": 1280,
  "height": 720,
  "frameRateLimit": null
}
```

Choose a nonblank title of up to 128 characters without control characters. Width accepts 320–16384 and height accepts 240–16384. Both specify the initial client size. Dragging a window edge only changes the current session.

Use `null` for VSync, `0` for uncapped or an integer from 1 to 1000 for an FPS cap. **F2** saves the final selection on clean exit. From a custom cap, F2 returns to VSync. Close and reopen the sample to check the saved mode in the title.

Omitted settings use defaults. An invalid value, misspelled key or duplicate key makes the sample use defaults for that run and log a warning. It leaves the file untouched. Correct it or move it aside to start fresh. The sample can still run when settings storage is unavailable.

## Find a session log

On Windows press **Win+R**, paste `%LOCALAPPDATA%\Divine.Engine\Logs` and press **Enter**. Open the newest `window-*.log` file. Linux uses `$XDG_DATA_HOME/Divine.Engine/Logs`, normally under `~/.local/share`.

The sample writes a separate UTF-8 file for each launch. A normal run records startup, successful initialization and clean exit. On failure, look for `[Error]` and the stage that failed, followed by the exception and stack trace. Interactive Windows sessions also show an error dialog. A handled fatal error returns exit code 1.

The sample also writes to standard error where available. If it cannot write the file, the window can still run. Logs stay local and remain until you delete them. Check for personal paths or other sensitive details before sharing a log.

## Try the input controls

Move the pointer inside the window. The [Moga White theme](src/Divine.Engine.Desktop/Cursors/README.md) by moyash applies to the client area only. The operating system still owns the title bar and borders.

| Control | Result |
| --- | --- |
| Mouse wheel in 2D | Cycle through all 17 cursor shapes, including animated Busy and Working |
| Home | Return to the default pointer |
| Hold left, right or middle mouse | Show the hand, precision or move cursor until released |
| Hold F1 | Show the help cursor |
| F2 | Cycle through frame rate modes |
| M in 2D | Switch between the triangle and the indexed gem |
| T in 2D or on the cube | Toggle the texture |
| 1 / 2 / 3 on the cube | Select Sunset, Lagoon or Magma |
| C | Switch between 2D and the [3D camera demo](#try-the-perspective-camera) |
| V in 3D | Switch between the cube and [441 towers](#try-frustum-culling) |
| G in 3D | Switch between the cube and [globe demo](#try-level-of-detail) |
| P in the globe view | Start or pause descent |
| B in globe orbit | Toggle detail colors |
| D in globe orbit | Switch between automatic and full detail |
| F in the tower view | Toggle frustum culling |
| I in the tower view | Toggle [instancing](#try-instancing) |
| Left drag or arrows in 3D | Orbit the scene |
| Wheel or W/S in 3D | Move closer or farther away |
| L on the cube | Toggle lighting |
| H on the lit cube | Toggle shadows |
| P on the lit cube | Start or pause the sun and lamps |
| R in 3D | Reset the camera and stop the lamps at their starting positions |
| Tab | Toggle mouse capture. The cursor disappears while captured. |
| Escape or switch away | Release capture |

The [sample](samples/Divine.Window/Program.cs) subscribes to `WindowApplication.InputUpdated`. Read `Keyboard` and `Mouse` with `WasPressed`, `IsDown` and `WasReleased`. Read `MousePosition`, `MouseDelta` and `ScrollDelta` during that callback. The same [InputState](src/Divine.Engine/Input/InputState.cs) is reused each update. Copy values if you need to keep them.

## Run the application lifecycle

Derive from [EngineApplication](src/Divine.Engine/EngineApplication.cs) and implement `OnInitialize`, `OnUpdate` and `OnShutdown`. Call `Run` once per instance. It blocks the caller until a stop request, cancellation or error. Release resources in `OnShutdown`, including anything acquired before an initialization failure.

For a working example, see the [lifecycle tests](tests/Divine.Engine.Tests/EngineApplicationTests.cs). To run only those tests from the solution root, use `dotnet test Divine.Engine.slnx --configuration Release --filter FullyQualifiedName~EngineApplicationTests`.

## Repository checks

[GitHub Actions](.github/workflows/ci.yml) checks documentation, compiles the solution and runs headless tests followed by a separate [window check](.github/check_window.py) under software OpenGL on pushes and pull requests to `main`. To check the documentation locally, run `python3 .github/check_docs.py` with Python 3.9 or later, or `py -3 .github/check_docs.py` on Windows.

- [Development status](DEVELOPMENT.md) records verification results, limitations and the next milestone.
- [Architecture](ARCHITECTURE.md) defines ownership and dependency boundaries.
- [Roadmap](ROADMAP.md) lists the planned phases.
- [Changelog](CHANGELOG.md) tracks unreleased changes.

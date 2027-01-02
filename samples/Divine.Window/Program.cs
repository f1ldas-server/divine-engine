using Divine.Engine;
using Divine.Engine.Desktop;
using Divine.Engine.Input;

return new SampleDiagnostics().Run(Start);

void Start(EngineLogger logger)
{
    if (args.Contains("--benchmark-water"))
    {
        WaterBenchmark.Run(logger);
        return;
    }

    var settings = WindowConfiguration.Load(logger, out var store);
    var app = new WindowApplication(settings.Title, settings.Width, settings.Height)
    {
        ShowFrameStats = true,
        Logger = logger,
        FrameRateLimit = settings.FrameRateLimit
    };
    var renderer = new TriangleRenderer(app);
    using var physics = new PhysicsDemo(app);
    var noise = new NoiseDemo(app);
    var chunks = new ChunkDemo(app);
    var terrain = new TerrainDemo(app, args.Contains("--precision"));
    var sphere = new SphereDemo(app);
    var water = new WaterDemo(app, args.Contains("--splash"));
    var flight = new FlightDemo(app);
    var astronomy = new AstronomyDemo(app);
    var view = args.Contains("--astronomy") ? SampleView.Astronomy
        : args.Contains("--flight") ? SampleView.Flight
        : args.Contains("--water") || args.Contains("--splash") ? SampleView.Water
        : args.Contains("--sphere") ? SampleView.Sphere
        : args.Contains("--terrain") || args.Contains("--precision") ? SampleView.Terrain
        : args.Contains("--chunks") ? SampleView.Chunks
        : args.Contains("--noise") ? SampleView.Noise
        : args.Contains("--physics") ? SampleView.Physics : SampleView.Standard;
    app.DepthTestingEnabled = NeedsDepth(view);
    var cursors = WindowApplication.AvailableCursors;
    int selected = 0;
    float scroll = 0;

    app.InputUpdated += input =>
    {
        if (input.IsFocused && input.Keyboard.WasPressed(Key.F2))
        {
            app.FrameRateLimit = app.FrameRateLimit switch
            {
                null => 60,
                60 => 144,
                144 => 0,
                _ => null
            };
        }

        var keys = input.Keyboard;
        var requested = keys.WasPressed(Key.F10) ? SampleView.Astronomy
            : keys.WasPressed(Key.F9) ? SampleView.Flight
            : keys.WasPressed(Key.F8) ? SampleView.Water
            : keys.WasPressed(Key.F7) ? SampleView.Sphere
            : keys.WasPressed(Key.F6) ? SampleView.Terrain
            : keys.WasPressed(Key.F5) ? SampleView.Chunks
            : keys.WasPressed(Key.F4) ? SampleView.Noise
            : keys.WasPressed(Key.F3) ? SampleView.Physics : SampleView.Standard;
        if (input.IsFocused && requested != SampleView.Standard)
        {
            view = view == requested ? SampleView.Standard : requested;
            app.DepthTestingEnabled = NeedsDepth(view) ||
                (view == SampleView.Standard && renderer.Camera.Active);
            app.DrawCounts = app.InstanceCounts = app.TriangleCounts = null;
            app.SetCursorCaptured(false);
            app.Cursor = WindowCursor.Pointer;
            physics.ResetClock();
            water.ResetClock();
            flight.ResetClock();
            astronomy.ResetClock();
        }
        if (view == SampleView.Astronomy)
        {
            astronomy.Update(input);
            return;
        }
        if (view == SampleView.Flight)
        {
            flight.Update(input);
            return;
        }
        if (view == SampleView.Water)
        {
            water.Update(input);
            return;
        }
        if (view == SampleView.Sphere)
        {
            sphere.Update(input);
            return;
        }
        if (view == SampleView.Terrain)
        {
            terrain.Update(input);
            return;
        }
        if (view == SampleView.Chunks)
        {
            chunks.Update(input);
            return;
        }
        if (view == SampleView.Noise)
        {
            noise.Update(input);
            return;
        }
        if (view == SampleView.Physics)
        {
            physics.Update(input);
            return;
        }
        renderer.Camera.UpdateInput(input);
        if (!input.IsFocused)
        {
            scroll = 0;
            app.Cursor = WindowCursor.Pointer;
            return;
        }

        if (input.Keyboard.WasPressed(Key.Escape))
            app.SetCursorCaptured(false);
        else if (input.Keyboard.WasPressed(Key.Tab))
            app.SetCursorCaptured(!app.IsCursorCaptured);

        if (!renderer.Camera.Active && input.Keyboard.WasPressed(Key.M))
            renderer.ShowGem = !renderer.ShowGem;

        if (!renderer.Camera.Active && input.Keyboard.WasPressed(Key.T))
            renderer.ShowTexture = !renderer.ShowTexture;

        scroll = renderer.Camera.Active ? 0 : scroll + input.ScrollDelta.Y;
        int steps = (int)scroll;
        scroll -= steps;
        selected = (selected + steps % cursors.Count + cursors.Count) % cursors.Count;
        if (input.Keyboard.WasPressed(Key.Home))
        {
            selected = 0;
            scroll = 0;
        }

        app.Cursor = input.Mouse.IsDown(MouseButton.Left) ? WindowCursor.Hand
            : input.Mouse.IsDown(MouseButton.Right) ? WindowCursor.Precise
            : input.Mouse.IsDown(MouseButton.Middle) ? WindowCursor.Move
            : input.Keyboard.IsDown(Key.F1) ? WindowCursor.Help
            : cursors[selected];
    };

    app.GraphicsInitialized += renderer.Initialize;
    app.Rendering += (width, height) =>
    {
        if (view == SampleView.Astronomy)
            astronomy.Draw(width, height);
        else if (view == SampleView.Flight)
            flight.Draw(width, height);
        else if (view == SampleView.Water)
            water.Draw(width, height);
        else if (view == SampleView.Sphere)
            sphere.Draw(width, height);
        else if (view == SampleView.Terrain)
            terrain.Draw(width, height);
        else if (view == SampleView.Chunks)
            chunks.Draw(width, height);
        else if (view == SampleView.Noise)
            noise.Draw(width, height);
        else if (view == SampleView.Physics)
            physics.Draw(width, height);
        else
            renderer.Draw(width, height);
    };
    app.GraphicsShutdown += astronomy.Dispose;
    app.GraphicsShutdown += flight.Dispose;
    app.GraphicsShutdown += water.Dispose;
    app.GraphicsShutdown += sphere.Dispose;
    app.GraphicsShutdown += terrain.Dispose;
    app.GraphicsShutdown += chunks.Dispose;
    app.GraphicsShutdown += noise.Dispose;
    app.GraphicsShutdown += physics.Shutdown;
    app.GraphicsShutdown += renderer.Shutdown;
    app.Run();
    if (store is not null)
        settings.Save(store, app.FrameRateLimit, logger);
}

static bool NeedsDepth(SampleView view) =>
    view is SampleView.Terrain or SampleView.Sphere or SampleView.Water or SampleView.Flight or SampleView.Astronomy;

internal enum SampleView { Standard, Physics, Noise, Chunks, Terrain, Sphere, Water, Flight, Astronomy }

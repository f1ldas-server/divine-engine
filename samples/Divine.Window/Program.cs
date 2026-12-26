using Divine.Engine;
using Divine.Engine.Desktop;
using Divine.Engine.Input;

return new SampleDiagnostics().Run(Start);

static void Start(EngineLogger logger)
{
    var settings = WindowConfiguration.Load(logger, out var store);
    var app = new WindowApplication(settings.Title, settings.Width, settings.Height)
    {
        ShowFrameStats = true,
        Logger = logger,
        FrameRateLimit = settings.FrameRateLimit
    };
    var renderer = new TriangleRenderer(app);
    var cursors = WindowApplication.AvailableCursors;
    int selected = 0;
    float scroll = 0;

    app.InputUpdated += input =>
    {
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

        if (input.Keyboard.WasPressed(Key.F2))
        {
            app.FrameRateLimit = app.FrameRateLimit switch
            {
                null => 60,
                60 => 144,
                144 => 0,
                _ => null
            };
        }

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
    app.Rendering += renderer.Draw;
    app.GraphicsShutdown += renderer.Shutdown;
    app.Run();
    if (store is not null)
        settings.Save(store, app.FrameRateLimit, logger);
}

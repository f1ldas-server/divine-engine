using Divine.Engine;
using Divine.Engine.Desktop;
using Divine.Engine.Input;

return new SampleDiagnostics().Run(Start);

static void Start(EngineLogger logger)
{
    string localData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData,
        Environment.SpecialFolderOption.Create);
    if (string.IsNullOrWhiteSpace(localData))
        throw new IOException("The local application data directory is unavailable.");

    var store = new ConfigurationStore<WindowConfiguration>(
        Path.Combine(localData, "Divine.Engine", "window.json"),
        () => new WindowConfiguration(), WindowConfiguration.Validate);
    var loaded = store.Load();
    if (loaded.Status == ConfigurationLoadStatus.InvalidDefaults)
        logger.Write(LogLevel.Warning,
            $"Settings file was invalid; defaults are active. Original file preserved. {loaded.Diagnostic}");

    var settings = loaded.Value;
    var app = new WindowApplication(settings.Title, settings.Width, settings.Height)
    {
        ShowFrameStats = true,
        Logger = logger,
        FrameRateLimit = settings.FrameRateLimit
    };
    var cursors = WindowApplication.AvailableCursors;
    int selected = 0;
    float scroll = 0;

    app.InputUpdated += input =>
    {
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

        scroll += input.ScrollDelta.Y;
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

    app.Run();
    settings.FrameRateLimit = app.FrameRateLimit;
    if (loaded.Status != ConfigurationLoadStatus.InvalidDefaults)
        store.Save(settings);
}

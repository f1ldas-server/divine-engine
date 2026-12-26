using Divine.Engine;

internal sealed class WindowConfiguration
{
    public string Title { get; set; } = "Divine Engine";
    public int Width { get; set; } = 1280;
    public int Height { get; set; } = 720;
    public int? FrameRateLimit { get; set; }

    // A null store disables saving for this run, preserving invalid or inaccessible files.
    public static WindowConfiguration Load(EngineLogger logger, out ConfigurationStore<WindowConfiguration>? store)
    {
        store = null;
        try
        {
            string root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData,
                Environment.SpecialFolderOption.Create);
            if (string.IsNullOrEmpty(root))
                throw new IOException("No local application data directory is available.");

            var candidate = new ConfigurationStore<WindowConfiguration>(
                Path.Combine(root, "Divine.Engine", "window.json"), () => new WindowConfiguration(), Validate);
            var result = candidate.Load();
            if (result.Status == ConfigurationLoadStatus.InvalidDefaults)
                logger.Write(LogLevel.Warning, $"Invalid window settings. Using defaults. {result.Diagnostic}");
            else
                store = candidate;

            return result.Value;
        }
        catch (Exception error) when (IsStorageFailure(error))
        {
            logger.Write(LogLevel.Warning, "Cannot read window settings. Using defaults.", error);
            return new WindowConfiguration();
        }
    }

    public void Save(ConfigurationStore<WindowConfiguration> store, int? limit, EngineLogger logger)
    {
        if (FrameRateLimit == limit && File.Exists(store.Path))
            return;

        FrameRateLimit = limit;
        try
        {
            store.Save(this);
        }
        catch (Exception error) when (IsStorageFailure(error))
        {
            logger.Write(LogLevel.Warning, "Cannot save window settings.", error);
        }
    }

    private static bool IsStorageFailure(Exception error) =>
        error is IOException or UnauthorizedAccessException or System.Security.SecurityException
            or NotSupportedException or ArgumentException;

    private static string? Validate(WindowConfiguration value)
    {
        if (string.IsNullOrWhiteSpace(value.Title) || value.Title.Length > 128 || value.Title.Any(char.IsControl))
            return "Title must contain between 1 and 128 printable characters.";
        if (value.Width is < 320 or > 16384)
            return "Width must be between 320 and 16384 pixels.";
        if (value.Height is < 240 or > 16384)
            return "Height must be between 240 and 16384 pixels.";
        if (value.FrameRateLimit is < 0 or > 1000)
            return "Frame rate limit must be null or between 0 and 1000.";
        return null;
    }
}

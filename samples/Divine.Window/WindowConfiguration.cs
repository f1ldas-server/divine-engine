using Divine.Engine;

internal sealed class WindowConfiguration
{
    public string Title { get; set; } = "Divine Engine";
    public int Width { get; set; } = 1280;
    public int Height { get; set; } = 720;
    public int? FrameRateLimit { get; set; }

    public static string? Validate(WindowConfiguration value)
    {
        if (string.IsNullOrWhiteSpace(value.Title) || value.Title.Length > 128)
            return "Title must contain between 1 and 128 characters.";
        if (value.Width is < 320 or > 16384)
            return "Width must be between 320 and 16384 pixels.";
        if (value.Height is < 240 or > 16384)
            return "Height must be between 240 and 16384 pixels.";
        if (value.FrameRateLimit is not null and (< 0 or > 1000))
            return "Frame rate limit must be null or between 0 and 1000.";
        return null;
    }
}

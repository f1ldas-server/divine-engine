using System.Diagnostics;
using System.IO.Compression;
using OpenTK.Windowing.Common.Input;

namespace Divine.Engine.Desktop;

public enum WindowCursor
{
    Pointer, Hand, Link, Point, Precise, Precise2, Move, Help, Text, Text2,
    Busy, Working, Pen, Unavailable, Vertical, Horizontal, Diag1, Diag2,
    Alternate, Pin, Person
}

internal sealed class MogaWhite
{
    private const int Size = 32;
    private const int PixelBytes = Size * Size * 4;
    private const int FramesPerSecond = 30;
    internal static IReadOnlyList<WindowCursor> Available { get; } = Array.AsReadOnly(
        Enum.GetValues<WindowCursor>().Where(shape => Resolve(shape) == shape).ToArray());
    private static readonly Dictionary<WindowCursor, MouseCursor[]> Shapes = Load();
    private WindowCursor _current;
    private long _start = Stopwatch.GetTimestamp();

    // Retain the original public cursor codes when a theme has fewer variants.
    private static WindowCursor Resolve(WindowCursor shape) => shape switch
    {
        WindowCursor.Hand or WindowCursor.Point => WindowCursor.Link,
        WindowCursor.Precise2 => WindowCursor.Precise,
        WindowCursor.Text2 => WindowCursor.Text,
        _ => shape
    };

    public MouseCursor GetFrame(WindowCursor shape)
    {
        shape = Resolve(shape);
        if (_current != shape)
        {
            _current = shape;
            _start = Stopwatch.GetTimestamp();
        }

        var frames = Shapes[shape];
        if (frames.Length == 1)
            return frames[0];

        var elapsed = Stopwatch.GetElapsedTime(_start);
        var index = (long)(elapsed.TotalSeconds * FramesPerSecond) % frames.Length;
        return frames[index];
    }

    private static Dictionary<WindowCursor, MouseCursor[]> Load()
    {
        using var resource = typeof(MogaWhite).Assembly.GetManifestResourceStream("MogaWhite.zip")
            ?? throw new InvalidDataException("Missing MogaWhite cursor resource.");
        using var archive = new ZipArchive(resource, ZipArchiveMode.Read);
        var result = new Dictionary<WindowCursor, MouseCursor[]>();
        foreach (var shape in Available)
        {
            var entry = archive.GetEntry($"{shape}.rgba")
                ?? throw new InvalidDataException($"Missing cursor {shape}.");
            int count = shape is WindowCursor.Busy or WindowCursor.Working ? 32 : 1;
            if (entry.Length != count * (PixelBytes + 2))
                throw new InvalidDataException($"Invalid cursor size for {shape}.");

            using var stream = entry.Open();
            var frames = new MouseCursor[count];
            for (int i = 0; i < count; i++)
            {
                int x = stream.ReadByte();
                int y = stream.ReadByte();
                if ((uint)x >= Size || (uint)y >= Size)
                    throw new InvalidDataException($"Invalid hotspot for {shape}.");
                var pixels = new byte[PixelBytes];
                stream.ReadExactly(pixels);
                frames[i] = new MouseCursor(x, y, Size, Size, pixels);
            }
            result[shape] = frames;
        }
        return result;
    }
}

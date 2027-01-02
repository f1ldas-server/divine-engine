using System.Diagnostics;
using System.Numerics;
using Divine.Engine.Astronomy;
using Divine.Engine.Desktop;
using Divine.Engine.Desktop.Rendering;
using Divine.Engine.Input;
using Divine.Engine.Rendering;

internal sealed partial class AstronomyDemo(WindowApplication window) : IDisposable
{
    private const double PlanetRadius = 6_371_000, MoonRadius = 1_280_000, StarRadius = 696_000_000;
    private static readonly Vector3d MoonOffset = new(-5_850_000, 2_100_000, 16_080_000);
    private static readonly KeplerOrbit PlanetOrbit = new(150_000_000_000, 0, 31_557_600,
        new(1, 0, 0), new(0, 1, 0));
    private static readonly KeplerOrbit MoonOrbit = new(MoonOffset.Length() / 0.9, 0.1, 27_000,
        MoonOffset, new(0, 1, 0));
    private readonly Stopwatch _clock = new();
    private double _seconds;
    private bool _playing;
    private AstronomicalRenderer? _renderer;
    private SampleCanvas? _canvas;
    private Texture2D? _noise;
    private int _view = 1;
    private const double StartYaw = 0.815, StartPitch = -0.035, StartFov = 40;
    private double _yaw = StartYaw, _pitch = StartPitch, _fov = StartFov;
    private bool _translated;

    private void Select(int view)
    {
        _view = view;
        (_yaw, _pitch, _fov) = view switch
        {
            2 => (-Math.PI / 2 + 0.12, -0.03, 27.0),
            3 => (-Math.PI / 2, -0.0007, 1.65),
            _ => (StartYaw, StartPitch, StartFov)
        };
    }

    public void ResetClock() => _clock.Reset();

    public void Update(InputState input)
    {
        if (!input.IsFocused)
        {
            ResetClock();
            return;
        }
        if (_playing) _seconds += _clock.Elapsed.TotalSeconds * 900;
        _clock.Restart();
        var keys = input.Keyboard;
        if (keys.WasPressed(Key.Space)) _playing = !_playing;
        if (keys.WasPressed(Key.D1)) Select(1);
        if (keys.WasPressed(Key.D2)) Select(2);
        if (keys.WasPressed(Key.D3)) Select(3);
        if (keys.WasPressed(Key.T)) _translated = !_translated;
        _fov = Math.Clamp(_fov * Math.Pow(0.82, input.ScrollDelta.Y), 0.1, 100);
        if (input.Mouse.IsDown(MouseButton.Left))
        {
            double sensitivity = _fov * Math.PI / (180 * 640);
            _yaw -= input.MouseDelta.X * sensitivity;
            _pitch = Math.Clamp(_pitch + input.MouseDelta.Y * sensitivity, -1.56, 1.56);
        }
        if (keys.WasPressed(Key.R))
        {
            Select(1);
            _translated = false;
            _playing = false;
            _seconds = 0;
        }
    }

    public void Draw(int width, int height)
    {
        _renderer ??= new AstronomicalRenderer(window, Surface);
        _noise ??= CreateNoise();
        _canvas ??= new SampleCanvas(window);

        WorldPosition star = _translated ? new(1e15, -1e15, 1e15) : default;
        var planet = star + PlanetOrbit.Sample(_seconds).Offset;
        var moon = planet + MoonOrbit.Sample(_seconds).Offset;
        var eye = _view switch
        {
            2 => planet + new Vector3d(2_000_000, 6_469_000, 0),
            3 => moon + new Vector3d(261_000_000, 360_000, 28_000),
            _ => planet + new Vector3d(-15_000_000, 1_500_000, 21_000_000)
        };
        double horizontal = Math.Cos(_pitch);
        var camera = new AstronomicalCamera(eye,
            new Vector3d(Math.Sin(_yaw) * horizontal, Math.Sin(_pitch), -Math.Cos(_yaw) * horizontal),
            new Vector3d(0, 1, 0), _fov, (double)width / height);

        var program = _renderer.Program;
        program.SetTexture("noiseTable", _noise);
        program.SetVector3("toStar", (star - eye).Normalized().ToVector3());
        program.SetVector3("toPlanet", (planet - eye).Normalized().ToVector3());
        program.SetFloat("planetSine", (float)(PlanetRadius / planet.DistanceTo(eye)));
        program.SetFloat("starSine", (float)(StarRadius / star.DistanceTo(eye)));
        program.SetFloat("pixelAngle", (float)(2 * camera.HalfHeight / height));
        _renderer.DrawSky(camera);
        // Deliberately submit the star last. A foreground moon must still eclipse it.
        program.SetFloat("body", 1);
        _renderer.DrawSphere(camera, moon, MoonRadius);
        program.SetFloat("body", 2);
        _renderer.DrawSphere(camera, planet, PlanetRadius);
        program.SetFloat("body", 3);
        _renderer.DrawSphere(camera, star, StarRadius);
        _renderer.FinishBackground();

        const int cyan = 0x68D5FF, white = 0xEBF4FF, muted = 0xA6BBD2, gold = 0xFFB756;
        _canvas.Stroke(new(40, 32), new(48, 32), _translated ? gold : cyan, 22);
        _canvas.Text(66, 22, "ASTRONOMY", white, 3);
        _canvas.Text(312, 25, _view switch { 2 => "LOW HORIZON", 3 => "PARTIAL ECLIPSE", _ => "PLANET AND MOON" }, cyan);
        _canvas.Text(595, 25, $"ALT {eye.DistanceTo(planet) / 1000 - PlanetRadius / 1000:F0} KM", white);
        _canvas.Text(855, 25, _translated ? "SHIFT 1 TRILLION KM PER AXIS" : "STAR AT WORLD ORIGIN", _translated ? gold : muted);
        _canvas.Text(40, 683, "1 SYSTEM", _view == 1 ? cyan : white);
        _canvas.Text(180, 683, "2 HORIZON", _view == 2 ? cyan : white);
        _canvas.Text(330, 683, "3 ECLIPSE", _view == 3 ? cyan : white);
        _canvas.Text(495, 683, "DRAG LOOK", muted);
        _canvas.Text(640, 683, "WHEEL ZOOM", muted);
        _canvas.Text(810, 683, "T TRANSLATE", _translated ? gold : white);
        _canvas.Text(980, 683, "R RESET", muted);
        _canvas.Text(1100, 683, _playing ? "SPACE PAUSE" : "SPACE PLAY", _playing ? gold : cyan);
        _canvas.Text(1120, 683, "F10 EXIT", white);
        // Fill behind the text last because the depth test keeps the first stroke at equal depth.
        _canvas.Stroke(new(0, 31), new(1280, 31), 0x060E1B, 62);
        _canvas.Stroke(new(0, 690), new(1280, 690), 0x060E1B, 60);
        _canvas.Flush(width, height);
    }

    // Pack adjacent noise slices into R and G, including the wraparound row and column.
    private Texture2D CreateNoise()
    {
        byte[] table = new byte[256 * 256], pixels = new byte[257 * 257 * 4];
        new Random(731).NextBytes(table);
        for (int y = 0; y <= 256; y++)
        for (int x = 0; x <= 256; x++)
        {
            int k = (y * 257 + x) * 4;
            pixels[k] = table[(y % 256) * 256 + x % 256];
            pixels[k + 1] = table[((y + 17) % 256) * 256 + (x + 37) % 256];
        }
        return window.CreateTexture2D(257, 257, pixels);
    }

    public void Dispose()
    {
        _canvas?.Dispose();
        _noise?.Dispose();
        _renderer?.Dispose();
    }
}

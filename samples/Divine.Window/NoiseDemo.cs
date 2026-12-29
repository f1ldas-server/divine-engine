using Divine.Engine.Desktop;
using Divine.Engine.Desktop.Rendering;
using Divine.Engine.Input;
using Divine.Engine.Terrain;

internal sealed class NoiseDemo(WindowApplication window) : IDisposable
{
    private const int Width = 1200, Height = 540;
    private const int InitialSeed = 42, InitialOctaves = 7;
    private int _seed = InitialSeed, _octaves = InitialOctaves;
    private bool _grayscale, _dirty = true;
    private SampleCanvas? _canvas;
    private readonly HeightMapView _map = new(window);
    private Texture2D? _field;

    public void Update(InputState input)
    {
        if (!input.IsFocused)
            return;
        var keys = input.Keyboard;
        var previous = (_seed, _octaves);
        if (keys.WasPressed(Key.Left)) _seed = (_seed + 9999) % 10000;
        if (keys.WasPressed(Key.Right)) _seed = (_seed + 1) % 10000;
        if (keys.WasPressed(Key.Up)) _octaves = Math.Min(8, _octaves + 1);
        if (keys.WasPressed(Key.Down)) _octaves = Math.Max(1, _octaves - 1);
        if (keys.WasPressed(Key.Space)) _grayscale = !_grayscale;
        if (keys.WasPressed(Key.R))
        {
            _seed = InitialSeed;
            _octaves = InitialOctaves;
            _grayscale = false;
        }
        _dirty |= previous != (_seed, _octaves);
    }

    private Texture2D Generate()
    {
        var noise = new TerrainNoise(_seed, frequency: 1.0 / 180, octaves: _octaves, persistence: 0.57);
        var pixels = new byte[Width * Height * 4];
        Parallel.For(0, Height, row =>
        {
            for (int col = 0; col < Width; col++)
            {
                double x = col - Width / 2, y = row - Height / 2;
                double value = noise.Sample2D(0.8 * x - 0.6 * y, 0.6 * x + 0.8 * y);
                HeightMapView.Pack(pixels, row * Width + col, value);
            }
        });
        return window.CreateTexture2D(Width, Height, pixels);
    }

    public void Draw(int width, int height)
    {
        _canvas ??= new SampleCanvas(window);
        if (_dirty)
        {
            var next = Generate();
            _field?.Dispose();
            _field = next;
            _dirty = false;
        }
        _map.Draw(width, height, _field!, Width, Height, _grayscale);

        const int white = 0xEBF4FF, muted = 0xA6BBD2, accent = 0x53E6CC;
        _canvas.Stroke(new(40, 43), new(48, 43), accent, 24);
        _canvas.Text(66, 33, "TERRAIN NOISE", white, 3);
        _canvas.Text(424, 36, $"SEED {_seed:D4}", accent);
        _canvas.Text(654, 36, $"OCTAVES {_octaves}", white);
        _canvas.Text(871, 36, "2D VALUE NOISE", muted);
        _canvas.Text(1132, 36, _grayscale ? "GRAYSCALE" : "   RELIEF", white);
        _canvas.Text(40, 669, "LEFT RIGHT  SEED", muted);
        _canvas.Text(326, 669, "UP DOWN  OCTAVES", muted);
        _canvas.Text(620, 669, _grayscale ? "SPACE  RELIEF" : "SPACE  GRAYSCALE", white);
        _canvas.Text(925, 669, "R  RESET", muted);
        _canvas.Text(1144, 669, "F4  EXIT", muted);
        _canvas.Flush(width, height);
    }

    public void Dispose()
    {
        _field?.Dispose();
        _map.Dispose();
        _canvas?.Dispose();
    }
}

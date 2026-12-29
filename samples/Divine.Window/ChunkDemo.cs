using Divine.Engine.Desktop;
using Divine.Engine.Desktop.Rendering;
using Divine.Engine.Input;
using Divine.Engine.Terrain;

internal sealed class ChunkDemo(WindowApplication window) : IDisposable
{
    private const int Columns = 7, Rows = 3, Cells = 128, Tile = 170;
    private const int Left = (1280 - Columns * Tile) / 2, Top = (720 - Rows * Tile) / 2;
    private const int Ink = 0x091626, White = 0xEBF4FF, Muted = 0xA6BBD2;
    private const int Mint = 0x53E6CC, Amber = 0xFFBD5C;
    private readonly TerrainChunkWindow _chunks = new(
        new TerrainChunkGrid(new TerrainNoise(42, 1.0 / 150, 7, persistence: 0.57), Cells),
        Columns / 2, Rows / 2);
    private readonly HeightMapView _map = new(window);
    private SampleCanvas? _canvas;
    private Texture2D? _field;
    private ChunkCoordinate _center;
    private TerrainChunkChanges? _changes;
    private bool _grid = true, _grayscale;

    public void Update(InputState input)
    {
        if (!input.IsFocused)
            return;
        var keys = input.Keyboard;
        int x = _center.X, z = _center.Z;
        if (keys.WasPressed(Key.Left)) x--;
        if (keys.WasPressed(Key.Right)) x++;
        if (keys.WasPressed(Key.Up)) z--;
        if (keys.WasPressed(Key.Down)) z++;
        _center = new(x, z);
        if (keys.WasPressed(Key.G)) _grid = !_grid;
        if (keys.WasPressed(Key.Space)) _grayscale = !_grayscale;
        if (keys.WasPressed(Key.R))
        {
            _center = default;
            _chunks.Clear();
            _grid = true;
            _grayscale = false;
        }
    }

    private Texture2D Upload()
    {
        // Adjacent chunks share a row or column in the texture, so shading crosses seams.
        const int width = Columns * Cells + 1, height = Rows * Cells + 1;
        var pixels = new byte[width * height * 4];
        foreach (var (key, chunk) in _chunks.Chunks)
        {
            int left = (key.X - _center.X + Columns / 2) * Cells;
            int top = (key.Z - _center.Z + Rows / 2) * Cells;
            for (int z = 0; z <= Cells; z++)
            for (int x = 0; x <= Cells; x++)
                HeightMapView.Pack(pixels, (top + z) * width + left + x, chunk[x, z]);
        }
        return window.CreateTexture2D(width, height, pixels);
    }

    public void Draw(int width, int height)
    {
        _canvas ??= new SampleCanvas(window);
        if (_chunks.Center != _center)
        {
            _changes = _chunks.MoveTo(_center);
            var next = Upload();
            _field?.Dispose();
            _field = next;
        }
        _map.Draw(width, height, _field!, Columns * Tile, Rows * Tile, _grayscale, includeEndpoints: true);
        var changes = _changes!;
        if (_grid)
            DrawGrid(_canvas, changes);

        _canvas.Stroke(new(45, 50), new(53, 50), Amber, 24);
        _canvas.Text(71, 40, "TERRAIN CHUNKS", White, 3);
        _canvas.Text(380, 43, $"X {_center.X}   Z {_center.Z}", Mint);
        _canvas.Text(635, 43, $"ACTIVE {_chunks.Chunks.Count}", White);
        _canvas.Text(832, 43, $"NEW {changes.Added.Count:D2}", Amber);
        _canvas.Text(979, 43, $"KEPT {changes.ReusedCount:D2}", Mint);
        _canvas.Text(1160, 43, $"OUT {changes.Removed.Count:D2}", Muted);

        _canvas.Text(45, 660, "ARROWS  MOVE", White);
        _canvas.Text(315, 660, _grid ? "G  HIDE GRID" : "G  SHOW GRID", Muted);
        _canvas.Text(585, 660, _grayscale ? "SPACE  RELIEF" : "SPACE  GRAYSCALE", Muted);
        _canvas.Text(923, 660, "R  RESET", Muted);
        _canvas.Text(1140, 660, "F5  EXIT", Muted);
        _canvas.Flush(width, height);
    }

    private void DrawGrid(SampleCanvas canvas, TerrainChunkChanges changes)
    {
        for (int x = Left; x <= Left + Columns * Tile; x += Tile)
            canvas.Stroke(new(x, Top), new(x, Top + Rows * Tile), Ink, 2);
        for (int y = Top; y <= Top + Rows * Tile; y += Tile)
            canvas.Stroke(new(Left, y), new(Left + Columns * Tile, y), Ink, 2);

        foreach (var key in _chunks.Chunks.Keys)
        {
            int x = Left + (key.X - _center.X + Columns / 2) * Tile;
            int y = Top + (key.Z - _center.Z + Rows / 2) * Tile;
            string label = $"{key.X} {key.Z}";
            int color = changes.Added.Contains(key) ? Amber : Mint;
            canvas.Stroke(new(x + 9, y + 21), new(x + 32 + 12 * label.Length, y + 21), Ink, 24);
            canvas.Stroke(new(x + 15, y + 21), new(x + 21, y + 21), color, 12);
            canvas.Text(x + 27, y + 14, label, White);
        }

        // Brackets identify the center independently of the new and retained markers.
        for (int dx = -1; dx <= 1; dx += 2)
        for (int dy = -1; dy <= 1; dy += 2)
        {
            int x = 640 + dx * (Tile / 2 - 3), y = 360 + dy * (Tile / 2 - 3);
            canvas.Stroke(new(x, y), new(x - dx * 32, y), White, 5);
            canvas.Stroke(new(x, y), new(x, y - dy * 32), White, 5);
        }
    }

    public void Dispose()
    {
        _field?.Dispose();
        _map.Dispose();
        _canvas?.Dispose();
    }
}

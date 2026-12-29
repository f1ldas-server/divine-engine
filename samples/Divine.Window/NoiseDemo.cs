using System.Numerics;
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
    private ShaderProgram? _shader;
    private Mesh? _quad;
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
                // Pack the height across two color channels to keep shallow slopes smooth.
                int height = (int)Math.Round((value + 1) * 32767.5);
                int i = 4 * (row * Width + col);
                pixels[i] = (byte)(height >> 8);
                pixels[i + 1] = (byte)(height & 255);
                pixels[i + 3] = 255;
            }
        });
        return window.CreateTexture2D(Width, Height, pixels);
    }

    public void Draw(int width, int height)
    {
        _canvas ??= new SampleCanvas(window);
        _shader ??= window.CreateShaderProgram(Vertex, Fragment);
        _quad ??= window.CreateMesh(
        [
            new(Vector3.Zero, default), new(Vector3.UnitX, default),
            new(new Vector3(1, 1, 0), default), new(Vector3.UnitY, default)
        ], [0, 1, 2, 0, 2, 3]);
        if (_dirty)
        {
            var next = Generate();
            _field?.Dispose();
            _field = next;
            _dirty = false;
        }
        _shader.SetFloat("aspect", (float)width / height * 720 / 1280);
        _shader.SetFloat("grayscale", _grayscale ? 1 : 0);
        _shader.SetTexture("field", _field!);
        _quad.Draw();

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

    private const string Vertex = """
        #version 330 core
        layout(location = 0) in vec3 position;
        uniform float aspect;
        out vec2 uv;
        void main() {
            uv = position.xy;
            vec2 clip = (uv * 2.0 - 1.0) * vec2(1200.0 / 1280.0, -540.0 / 720.0);
            gl_Position = vec4(clip * min(vec2(1), vec2(1 / aspect, aspect)), 0, 1);
        }
        """;

    private const string Fragment = """
        #version 330 core
        uniform sampler2D field;
        uniform float grayscale;
        in vec2 uv;
        out vec4 color;

        float heightAt(vec2 p) {
            return dot(texture(field, p).rg, vec2(256.0, 1.0) / 257.0);
        }

        void main() {
            float h = heightAt(uv);
            if (grayscale > 0.5) {
                color = vec4(vec3(h), 1.0);
                return;
            }
            vec2 d = 1.0 / vec2(textureSize(field, 0));
            float dx = heightAt(uv + vec2(d.x, 0)) - heightAt(uv - vec2(d.x, 0));
            float dy = heightAt(uv + vec2(0, d.y)) - heightAt(uv - vec2(0, d.y));
            vec3 normal = normalize(vec3(-dx, -dy, 0.010));
            float light = dot(normal, normalize(vec3(-0.65, -0.75, 0.7)));

            vec3 rgb = mix(vec3(0.035, 0.10, 0.24), vec3(0.06, 0.43, 0.55), smoothstep(0.23, 0.48, h));
            rgb = mix(rgb, vec3(0.27, 0.70, 0.62), smoothstep(0.44, 0.53, h));
            rgb = mix(rgb, vec3(0.90, 0.78, 0.49), smoothstep(0.52, 0.65, h));
            rgb = mix(rgb, vec3(1.0, 0.97, 0.88), smoothstep(0.65, 0.77, h));
            float levels = h * 20.0;
            float edge = abs(fract(levels + 0.5) - 0.5);
            float contour = 1.0 - smoothstep(0.0, max(0.001, fwidth(levels)), edge);
            color = vec4(rgb * (0.76 + 0.48 * light) * (1.0 - 0.27 * contour), 1.0);
        }
        """;

    public void Dispose()
    {
        _field?.Dispose();
        _quad?.Dispose();
        _shader?.Dispose();
        _canvas?.Dispose();
    }
}

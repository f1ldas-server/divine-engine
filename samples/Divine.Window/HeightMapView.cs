using System.Numerics;
using Divine.Engine.Desktop;
using Divine.Engine.Desktop.Rendering;

internal sealed class HeightMapView(WindowApplication window) : IDisposable
{
    private ShaderProgram? _shader;
    private Mesh? _quad;

    public static void Pack(byte[] pixels, int index, double value)
    {
        // Pack the height across two color channels to keep shallow slopes smooth.
        int height = (int)Math.Round((value + 1) * 32767.5);
        int i = 4 * index;
        pixels[i] = (byte)(height >> 8);
        pixels[i + 1] = (byte)(height & 255);
        pixels[i + 3] = 255;
    }

    public void Draw(int width, int height, Texture2D field, int mapWidth, int mapHeight,
        bool grayscale, bool includeEndpoints = false)
    {
        _shader ??= window.CreateShaderProgram(Vertex, Fragment);
        _quad ??= window.CreateMesh(
        [
            new(Vector3.Zero, default), new(Vector3.UnitX, default),
            new(new Vector3(1, 1, 0), default), new(Vector3.UnitY, default)
        ], [0, 1, 2, 0, 2, 3]);
        _shader.SetFloat("aspect", (float)width / height * 720 / 1280);
        _shader.SetFloat("mapWidth", mapWidth);
        _shader.SetFloat("mapHeight", mapHeight);
        _shader.SetFloat("inset", includeEndpoints ? 0.5f : 0);
        _shader.SetFloat("grayscale", grayscale ? 1 : 0);
        _shader.SetTexture("field", field);
        _quad.Draw();
    }

    private const string Vertex = """
        #version 330 core
        layout(location = 0) in vec3 position;
        uniform float aspect;
        uniform float mapWidth;
        uniform float mapHeight;
        uniform float inset;
        uniform sampler2D field;
        out vec2 uv;
        void main() {
            // Map shared edge samples to the exact border of the displayed rectangle.
            vec2 margin = inset / vec2(textureSize(field, 0));
            uv = mix(margin, 1.0 - margin, position.xy);
            vec2 clip = (position.xy * 2.0 - 1.0) * vec2(mapWidth / 1280.0, -mapHeight / 720.0);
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
        _quad?.Dispose();
        _shader?.Dispose();
    }
}

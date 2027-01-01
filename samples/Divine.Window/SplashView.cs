using System.Numerics;
using Divine.Engine.Desktop;
using Divine.Engine.Desktop.Rendering;
using Divine.Engine.Input;
using Divine.Engine.Physics;
using Divine.Engine.Rendering;

internal sealed class SplashView(WindowApplication window) : IDisposable
{
    private const int Size = 32;
    private readonly PerspectiveCamera _camera = new(50, 0.1f, 260);
    private readonly byte[] _pixels = new byte[Size * Size * 4];
    private MeshInstance[] _instances = [];
    private Texture2D? _surface;
    private ShaderProgram? _program;
    private Mesh? _grid, _sphere, _sky;
    private float _yaw = 0.35f, _pitch = 0.21f, _distance = 6.0f;

    public void Update(InputState input)
    {
        if (input.Mouse.IsDown(MouseButton.Left))
        {
            _yaw -= input.MouseDelta.X * 0.006f;
            _pitch = Math.Clamp(_pitch + input.MouseDelta.Y * 0.005f, 0.03f, 1.53f);
        }
        _distance = Math.Clamp(_distance - input.ScrollDelta.Y * 0.4f, 3.2f, 12);
        if (input.Keyboard.WasPressed(Key.R))
            (_yaw, _pitch, _distance) = (0.35f, 0.21f, 6);
    }

    private Mesh Grid(int columns, int rows, Func<float, float, Vector3> point)
    {
        var vertices = new MeshVertex[(columns + 1) * (rows + 1)];
        var indices = new uint[columns * rows * 6];
        int i = 0;
        for (int y = 0; y <= rows; y++)
        for (int x = 0; x <= columns; x++)
        {
            uint a = (uint)(y * (columns + 1) + x);
            vertices[a] = new MeshVertex(point((float)x / columns, (float)y / rows), default);
            if (x == columns || y == rows)
                continue;
            uint b = a + (uint)columns + 1;
            indices[i++] = a;
            indices[i++] = b;
            indices[i++] = a + 1;
            indices[i++] = b;
            indices[i++] = b + 1;
            indices[i++] = a + 1;
        }
        return window.CreateMesh(vertices, indices);
    }

    private static float Extent(float uv)
    {
        float s = 2 * uv - 1;
        return s * (5 + 135 * MathF.Pow(s, 6));
    }

    // Splat particle caps into a small height and foam map. Only the highest cap at each sample is visible.
    private void Reconstruct(SphFluid fluid)
    {
        Array.Clear(_pixels);
        float scale = Size / (2 * fluid.Max.X);
        for (int i = 0; i < fluid.Positions.Length; i++)
        {
            var p = fluid.Positions[i];
            if (p.Y < -0.55f || p.Y > 0.38f)
                continue;
            float x = (p.X - fluid.Min.X) * scale - 0.5f;
            float z = (p.Z - fluid.Min.Z) * scale - 0.5f;
            float speed = fluid.Velocities[i].Length();
            for (int v = Math.Max(0, (int)z - 3); v <= Math.Min(Size - 1, (int)z + 3); v++)
            for (int u = Math.Max(0, (int)x - 3); u <= Math.Min(Size - 1, (int)x + 3); u++)
            {
                float d2 = (u - x) * (u - x) + (v - z) * (v - z);
                float h = p.Y + 0.17f - 0.022f * d2;
                int index = 4 * (v * Size + u);
                byte height = (byte)Math.Clamp(128 + h * 230, 0, 255);
                if (height <= _pixels[index])
                    continue;
                _pixels[index] = height;
                _pixels[index + 1] = (byte)Math.Clamp(65 * (speed - 1.4f) + 580 * (h - 0.14f), 0, 255);
            }
        }
        if (_surface == null)
            _surface = window.CreateTexture2D(Size, Size, _pixels);
        else
            _surface.Update(_pixels);
    }

    public void Draw(int width, int height, float seconds, Splash splash, bool particles)
    {
        _program ??= window.CreateShaderProgram(Vertex, Fragment);
        _grid ??= Grid(224, 224, (u, v) => new(Extent(u), 0, Extent(v)));
        _sphere ??= Grid(24, 16, (u, v) =>
        {
            float a = u * MathF.Tau, b = (v - 0.5f) * MathF.PI;
            return new(MathF.Sin(a) * MathF.Cos(b), MathF.Sin(b), MathF.Cos(a) * MathF.Cos(b));
        });
        _sky ??= window.CreateMesh(
        [
            new(new Vector3(-1, -1, 0), default), new(new Vector3(3, -1, 0), default),
            new(new Vector3(-1, 3, 0), default)
        ], [0, 1, 2]);
        var fluid = splash.Fluid;
        var target = new Vector3(0, particles ? 0.28f : 0.66f, 0);
        float distance = _distance + (particles ? 1.8f : 0);
        var eye = target + distance * new Vector3(MathF.Sin(_yaw) * MathF.Cos(_pitch),
            MathF.Sin(_pitch), MathF.Cos(_yaw) * MathF.Cos(_pitch));
        _camera.LookAt(eye, target, Vector3.UnitY);
        float aspect = (float)width / height;
        var ball = splash.Ball;
        float radius = ((SphereShape)ball.Shape!).Radius;
        Reconstruct(fluid);
        _program.SetTexture("surface", _surface!);
        _program.SetMatrix4("vp", _camera.GetViewProjection(aspect));
        _program.SetVector3("eye", eye);
        _program.SetVector3("ball", ball.Position);
        _program.SetFloat("screenHeight", height);
        _program.SetFloat("aspect", aspect);
        _program.SetFloat("seconds", seconds);
        _program.SetFloat("extent", fluid.Max.X);
        if (_instances.Length < fluid.Positions.Length + 1)
            _instances = new MeshInstance[fluid.Positions.Length + 1];
        _instances[0] = new(Matrix4x4.CreateScale(radius) * Matrix4x4.CreateTranslation(ball.Position), Vector4.UnitX);
        int count = 1;
        foreach (var p in fluid.Positions)
        {
            if (!particles && p.Y < 0.085f)
                continue;
            float size = particles ? fluid.Spacing * 0.47f : 0.053f;
            _instances[count++] = new(Matrix4x4.CreateScale(size) * Matrix4x4.CreateTranslation(p),
                new Vector4(0, particles ? 1 : 0, 0, 0));
        }
        _program.SetFloat("pass", 1);
        _sphere.DrawInstanced(_instances, count);
        if (!particles)
        {
            _program.SetFloat("pass", 0);
            _grid.Draw();
        }
        _program.SetFloat("pass", 2);
        _sky.Draw();
        int triangles = _sphere.TriangleCount * count + (particles ? 0 : _grid.TriangleCount) + 1;
        window.TriangleCounts = (triangles, triangles);
    }

    public void Dispose()
    {
        _surface?.Dispose();
        _grid?.Dispose();
        _sphere?.Dispose();
        _sky?.Dispose();
        _program?.Dispose();
    }

    private const string Vertex = "#version 330 core\n" + OceanShader.VertexSource + "\n" + """
        layout(location=0) in vec3 position;
        layout(location=4) in mat4 model;
        layout(location=8) in vec4 data;
        uniform mat4 vp;
        uniform sampler2D surface;
        uniform vec3 eye;
        uniform float seconds, pass, extent;
        out vec3 world, n;
        out vec2 kind;
        out float foam;
        vec2 sampleFluid(vec2 p) {
            vec2 uv = 0.5 + 0.5 * p / extent;
            vec2 value = texture(surface, uv).rg;
            return vec2((value.r * 255.0 - 128.0) / 230.0, value.g);
        }
        void main() {
            kind = data.xy;
            foam = 0.0;
            if (pass > 1.5) {
                gl_Position = vec4(position.xy, 0.99999, 1);
                vec4 farPoint = inverse(vp) * vec4(position.xy, 1, 1);
                world = farPoint.xyz / farPoint.w;
                n = vec3(0,1,0);
                return;
            }
            if (pass > 0.5) {
                world = (model * vec4(position,1)).xyz;
                n = position;
            } else {
                world = divineOcean(position, vec3(0,1,0), seconds, n);
                vec2 p = position.xz;
                float weight = 1.0 - smoothstep(0.68, 1.04, length(p) / extent);
                if (weight > 0.0) {
                    vec2 local = sampleFluid(p);
                    vec2 d = vec2(0.12,0);
                    vec3 slope = vec3(sampleFluid(p-d.xy).x - sampleFluid(p+d.xy).x, 0.24,
                                      sampleFluid(p-d.yx).x - sampleFluid(p+d.yx).x);
                    world = mix(world, vec3(p.x,local.x,p.y), weight);
                    n = mix(n, normalize(slope), weight);
                    foam = local.y * weight;
                }
            }
            gl_Position = vp * vec4(world,1);
        }
        """;

    private const string Fragment = "#version 330 core\n" + OceanShader.FragmentSource + "\n" + """
        in vec3 world, n;
        in vec2 kind;
        in float foam;
        uniform vec3 eye, ball;
        uniform float pass, seconds, aspect, screenHeight;
        out vec4 color;
        const vec3 sun = vec3(-0.45,0.22,-0.865);
        const vec3 mist = vec3(1.0,0.66,0.38);
        vec3 sky(vec3 d) {
            float glow = max(dot(d,sun),0.0);
            vec3 air = mix(mist, vec3(0.07,0.32,0.63), smoothstep(-0.05,0.35,d.y));
            return air + vec3(1,0.75,0.44) * (0.65*pow(glow,18.0) + 2.0*pow(glow,320.0)
                + 6.0*smoothstep(0.9996,0.9998,glow));
        }
        void main() {
            if (abs(gl_FragCoord.y / screenHeight - 0.5) > 0.412 * min(1.0,aspect*0.5625))
                discard;
            vec3 v = normalize(eye-world);
            vec3 normal = normalize(n);
            vec3 rgb;
            if (pass > 1.5) {
                rgb = sky(-v);
            } else if (pass > 0.5) {
                float rim = pow(1.0 - clamp(dot(v,normal),0.0,1.0),3.0);
                float diffuse = max(dot(normal,sun),0.0);
                float highlight = pow(max(dot(reflect(-v,normal),sun),0.0),120.0);
                float band = smoothstep(0.105,0.12,abs(normal.y));
                vec3 paint = mix(vec3(1,0.97,0.86), vec3(1.0,0.095,0.008), band);
                vec3 drop = mix(vec3(0.55,0.92,1), vec3(0.015,0.36,0.68), kind.y);
                rgb = mix(drop,paint,kind.x) * (0.42 + 0.16 * normal.y + 0.9 * diffuse);
                rgb += sky(reflect(-v,normal)) * (0.035 + 0.45 * rim) + 1.7 * highlight;
            } else {
                normal = divineRipples(world,normal,seconds);
                vec3 r = reflect(-v,normal);
                vec3 delta = ball - world;
                float separation = length(delta - r * max(0.0,dot(delta,r)));
                vec3 reflected = mix(sky(r), vec3(1,0.12,0.02), 1.0 - smoothstep(0.58,0.73,separation));
                float shadow = smoothstep(0.35,0.85,length(delta - sun * max(0.0,dot(delta,sun))));
                vec3 light = vec3(0.48,0.65,0.86) + shadow * max(0.0,dot(normal,sun)) * vec3(1.5,1.2,0.86);
                rgb = divineWater(normal,v,sun,light,reflected,1.35-world.y,foam);
                rgb *= 0.68 + 0.32 * shadow;
                rgb = mix(rgb,sky(-v),smoothstep(22.0,120.0,length(eye-world)));
            }
            color = vec4(sqrt(rgb),1);
        }
        """;
}

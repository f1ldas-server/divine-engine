using System.Numerics;
using Divine.Engine.Astronomy;
using Divine.Engine.Rendering;
using OpenTK.Graphics.OpenGL4;

namespace Divine.Engine.Desktop.Rendering;

/// <summary>
/// Draw distant opaque spheres into a dedicated logarithmic depth pass. Enable window depth testing,
/// draw before local geometry, then call FinishBackground to retain colour and reset depth.
/// </summary>
public sealed class AstronomicalRenderer : IDisposable
{
    private readonly WindowApplication _window;
    private readonly Mesh _quad;
    private bool _disposed;

    /// <summary>Set material uniforms here. The renderer owns the program and reserves the astro prefix.</summary>
    public ShaderProgram Program { get; }

    /// <summary>
    /// Supply GLSL 330 definitions of vec3 shadeSky(vec3 ray) and vec3 shadeSphere(vec3 ray, vec3 normal).
    /// Both receive world-space unit vectors. The ray points away from the observer.
    /// </summary>
    public AstronomicalRenderer(WindowApplication window, string shadingSource)
    {
        ArgumentNullException.ThrowIfNull(window);
        ArgumentException.ThrowIfNullOrWhiteSpace(shadingSource);
        _window = window;
        Program = window.CreateShaderProgram(Vertex, Fragment + "\n" + shadingSource);
        try
        {
            _quad = window.CreateMesh([
                new(Vector3.Zero, default), new(Vector3.UnitX, default),
                new(new Vector3(1, 1, 0), default), new(Vector3.UnitY, default)
            ], [0, 1, 2, 0, 2, 3]);
        }
        catch
        {
            Program.Dispose();
            throw;
        }
    }

    private void CheckPass()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _window.RequireGraphicsContext();
        if (!_window.DepthTestingEnabled)
            throw new InvalidOperationException("Enable depth testing before rendering astronomical bodies.");
    }

    public void DrawSky(AstronomicalCamera camera)
    {
        CheckPass();
        ArgumentNullException.ThrowIfNull(camera);
        Draw(camera, -Vector2.One, Vector2.One, Vector3.Zero, 0, 0);
    }

    /// <summary>Submit a bounded quad when the sphere may be visible. Submission order is arbitrary.</summary>
    public bool DrawSphere(AstronomicalCamera camera, WorldPosition center, double radius)
    {
        CheckPass();
        ArgumentNullException.ThrowIfNull(camera);
        if (!camera.TryProject(center, radius, out var sphere))
            return false;

        // Transform before narrowing so a small disc stays centered even at high magnification.
        Vector3 direction = new(
            (float)Vector3d.Dot(sphere.Direction, camera.Right),
            (float)Vector3d.Dot(sphere.Direction, camera.Up),
            (float)Vector3d.Dot(sphere.Direction, camera.Forward));
        Draw(camera, sphere.Min, sphere.Max, direction, (float)(radius / sphere.Distance),
            (float)Math.Log2(sphere.SurfaceDistance));
        return true;
    }

    private void Draw(AstronomicalCamera camera, Vector2 min, Vector2 max, Vector3 direction,
        float ratio, float logSurface)
    {
        var right = camera.Right.ToVector3();
        var up = camera.Up.ToVector3();
        var forward = camera.Forward.ToVector3();
        // GLSL sees the three basis columns followed by the image-plane half extents.
        Program.SetMatrix4("astroView", new Matrix4x4(
            right.X, right.Y, right.Z, 0,
            up.X, up.Y, up.Z, 0,
            forward.X, forward.Y, forward.Z, 0,
            (float)camera.HalfWidth, (float)camera.HalfHeight, 0, 1));
        Program.SetVector3("astroMin", new(min, ratio));
        Program.SetVector3("astroMax", new(max, logSurface));
        Program.SetVector3("astroCenter", direction);
        _quad.Draw();
    }

    /// <summary>Clear only depth so ordinary local meshes and overlays can draw against the sky.</summary>
    public void FinishBackground()
    {
        CheckPass();
        GL.Clear(ClearBufferMask.DepthBufferBit);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _quad.Dispose();
        Program.Dispose();
        _disposed = true;
    }

    private const string Vertex = """
        #version 330 core
        layout(location = 0) in vec3 position;
        uniform vec3 astroMin, astroMax;
        uniform mat4 astroView;
        out vec3 astroRay;
        void main() {
            vec2 clip = mix(astroMin.xy, astroMax.xy, position.xy);
            astroRay = vec3(clip * astroView[3].xy, 1.0);
            gl_Position = vec4(clip, 0.0, 1.0);
        }
        """;

    private const string Fragment = """
        #version 330 core
        uniform mat4 astroView;
        uniform vec3 astroMin, astroMax, astroCenter;
        in vec3 astroRay;
        out vec4 astroColor;
        vec3 shadeSky(vec3 ray);
        vec3 shadeSphere(vec3 ray, vec3 normal);
        void main() {
            vec3 ray = normalize(astroRay);
            mat3 basis = mat3(astroView);
            float r = astroMin.z;
            if (r == 0.0) {
                gl_FragDepth = 0.9999999;
                astroColor = vec4(shadeSky(basis * ray), 1.0);
                return;
            }

            // Perpendicular distance in body radii avoids subtracting two nearly equal squares.
            float along = dot(astroCenter, ray);
            vec3 axis = cross(astroCenter, ray) / r;
            float b2 = dot(axis, axis);
            if (along <= 0.0 || b2 > 1.0) discard;
            float chord = sqrt(1.0 - b2);
            vec3 normal = cross(axis, ray) - chord * ray;

            // Rationalized near root: (distance - radius) * (1 + r) / (along + r * chord).
            float logMetres = astroMax.z + log2((1.0 + r) / (along + r * chord));
            gl_FragDepth = clamp((logMetres + 20.0) / 120.0, 0.0, 0.999999);
            astroColor = vec4(shadeSphere(basis * ray, basis * normal), 1.0);
        }
        """;
}

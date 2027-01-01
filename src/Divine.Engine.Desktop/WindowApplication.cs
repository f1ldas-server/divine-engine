using Divine.Engine.Desktop.Rendering;
using Divine.Engine.Input;
using Divine.Engine.Rendering;
using Divine.Engine.Terrain;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using OpenTK.Windowing.Common;
using OpenTK.Windowing.Desktop;

namespace Divine.Engine.Desktop;

/// <summary>Runs a single resizable OpenGL window on the process main thread.</summary>
public sealed class WindowApplication : EngineApplication
{
    [ThreadStatic]
    private static string? _glfwFailure;

    private readonly string _title;
    private readonly Vector2i _clientSize;
    private readonly FrameClock _clock = new(TimeProvider.System);
    private NativeWindow? _window;
    private Thread? _graphicsThread;
    private Vector2i _viewportSize;
    private bool _suspended;
    private bool _depthActive;
    private WindowInput? _input;

    /// <summary>Enable depth testing and clear depth before each draw. Off by default for 2D applications.</summary>
    public bool DepthTestingEnabled { get; set; }

    /// <summary>Raised after native events and before presentation. Read the live state here.</summary>
    public event Action<InputState>? InputUpdated;

    /// <summary>Create rendering resources here with the window's OpenGL context current.</summary>
    public event Action? GraphicsInitialized;

    /// <summary>Draw after clearing and before swapping. Dimensions are framebuffer pixels.</summary>
    public event Action<int, int>? Rendering;

    /// <summary>Release resources before context destruction, including after partial graphics setup.</summary>
    public event Action? GraphicsShutdown;

    /// <summary>Compile and link GLSL sources on the window thread. Dispose before graphics shutdown ends.</summary>
    public ShaderProgram CreateShaderProgram(string vertexSource, string fragmentSource) =>
        new(this, vertexSource, fragmentSource);

    /// <summary>Compile a program with a geometry stage between vertex and fragment processing.</summary>
    public ShaderProgram CreateShaderProgram(string vertexSource, string fragmentSource, string geometrySource)
    {
        ArgumentNullException.ThrowIfNull(geometrySource);
        return new(this, vertexSource, fragmentSource, geometrySource);
    }

    /// <summary>Upload static triangles on the window thread. Input arrays may be reused after upload.</summary>
    public Mesh CreateMesh(MeshVertex[] vertices, uint[] indices) => new(this, vertices, indices);

    /// <summary>Upload a chunk-local or planet-centered surface. The caller owns the returned mesh.</summary>
    public Mesh CreateTerrainMesh(TerrainMesh terrain)
    {
        ArgumentNullException.ThrowIfNull(terrain);
        RequireGraphicsContext();
        var source = terrain.Vertices;
        var vertices = new MeshVertex[source.Length];
        for (int i = 0; i < source.Length; i++)
        {
            ref readonly var v = ref source[i];
            vertices[i] = new MeshVertex(v.Position, System.Numerics.Vector3.One, v.TexCoord, v.Normal);
        }
        return CreateMesh(vertices, terrain.Indices.ToArray());
    }

    /// <summary>Allocate one directional depth layer and six more for each requested point light.</summary>
    public ShadowMap CreateShadowMap(int resolution = 512, int pointLightCapacity = 0) =>
        new(this, resolution, pointLightCapacity);

    /// <summary>Cache direct sunlight through a spherical atmosphere for use in fragment shaders.</summary>
    public AtmosphereMap CreateAtmosphereMap(PlanetAtmosphere atmosphere) => new(this, atmosphere);

    /// <summary>Upload tightly packed RGBA8 rows, top first. The array can be reused after upload.</summary>
    public Texture2D CreateTexture2D(int width, int height, byte[] rgba, TextureFilter filter = TextureFilter.Linear) =>
        new(this, width, height, rgba, filter);

    /// <summary>Decode a trusted image from a readable, seekable stream. The caller owns the stream.</summary>
    public Texture2D LoadTexture2D(Stream stream, TextureFilter filter = TextureFilter.Linear)
    {
        ArgumentNullException.ThrowIfNull(stream);
        if (!stream.CanRead || !stream.CanSeek)
            throw new ArgumentException("A readable, seekable image stream is required.", nameof(stream));
        RequireGraphicsContext();
        var image = StbImageSharp.ImageResult.FromStream(stream, StbImageSharp.ColorComponents.RedGreenBlueAlpha);
        return CreateTexture2D(image.Width, image.Height, image.Data, filter);
    }

    internal void RequireGraphicsContext()
    {
        if (_graphicsThread != Thread.CurrentThread || _window?.Context.IsCurrent != true)
            throw new InvalidOperationException("The window's OpenGL context must be current on its owning thread.");
    }

    /// <summary>Measurements through the last completed swap. Delta is zero on the first frame.</summary>
    public FrameTiming Timing => _clock.Current;

    /// <summary>Show FPS, last frame duration and pacing mode in the title.</summary>
    public bool ShowFrameStats { get; init; }

    /// <summary>Optional application-reported draw counts for the frame stats title.</summary>
    public (int Submitted, int Total)? DrawCounts { get; set; }

    /// <summary>Optional instance count before and after culling, reported as submitted / total.</summary>
    public (int Submitted, int Total)? InstanceCounts { get; set; }

    /// <summary>Optional submitted triangle count compared with full detail for the same objects.</summary>
    public (int Submitted, int FullDetail)? TriangleCounts { get; set; }

    /// <summary>Set on the window thread. Null requests VSync, zero is uncapped, 1–1000 caps FPS.</summary>
    public int? FrameRateLimit
    {
        get => _clock.Limit;
        set
        {
            if (_clock.Limit == value)
                return;

            _clock.Limit = value;
            if (_window is not null)
                _window.VSync = value is null ? VSyncMode.On : VSyncMode.Off;
        }
    }

    /// <summary>Distinct designs in the active theme, in preview order.</summary>
    public static IReadOnlyList<WindowCursor> AvailableCursors => MogaWhite.Available;

    /// <summary>The theme shape to display while the cursor is free.</summary>
    public WindowCursor Cursor { get; set; } = WindowCursor.Pointer;

    public bool IsCursorCaptured => _input?.Captured ?? false;

    /// <summary>Call on the window thread during InputUpdated. Focus loss always releases capture.</summary>
    public void SetCursorCaptured(bool captured)
    {
        var input = _input ?? throw new InvalidOperationException("The window is not running.");
        input.SetCapture(captured);
    }

    public WindowApplication(string title, int width, int height)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);

        _title = title;
        _clientSize = new Vector2i(width, height);
    }

    protected override void OnInitialize()
    {
        // Never throw across GLFW's native callback boundary. The process-wide callback
        // retains no window or logger. Surface the first error back on the owning thread.
        _glfwFailure = null;
        GLFWProvider.SetErrorCallback(static (code, description) =>
            _glfwFailure ??= $"GLFW {code}: {description}");
        GLFWProvider.EnsureInitialized();
        CheckGlfw();

        _window = new NativeWindow(new NativeWindowSettings
        {
            Title = _title,
            ClientSize = _clientSize,
            WindowBorder = WindowBorder.Resizable,
            API = ContextAPI.OpenGL,
            APIVersion = new Version(3, 3),
            Profile = ContextProfile.Core,
            DepthBits = 24,
            Flags = ContextFlags.ForwardCompatible,
            Vsync = FrameRateLimit is null ? VSyncMode.On : VSyncMode.Off
        });

        CheckGlfw();
        _input = new WindowInput(_window);
        _input.ApplyCursor(Cursor);
        GL.ClearColor(10f / 255f, 18f / 255f, 32f / 255f, 1f);
        CheckGlfw();
        _graphicsThread = Thread.CurrentThread;
        GraphicsInitialized?.Invoke();
    }

    protected override void OnUpdate()
    {
        var window = _window!;
        var input = _input!;
        input.State.BeginUpdate();
        var wait = _clock.Remaining;
        if (_suspended || wait > TimeSpan.Zero)
        {
            // Input can wake this wait early. Bound it to keep cancellation responsive.
            window.ProcessEvents(_suspended ? 0.1 : Math.Min(0.1, wait.TotalSeconds));
        }
        else
        {
            window.NewInputFrame();
            NativeWindow.ProcessWindowEvents(waitForEvents: false);
        }

        CheckGlfw();
        if (window.IsExiting)
        {
            RequestStop();
            return;
        }

        InputUpdated?.Invoke(input.State);
        input.ApplyCursor(Cursor);

        // Framebuffer pixels can differ from logical window units on scaled displays.
        var size = window.FramebufferSize;
        _suspended = size.X <= 0 || size.Y <= 0 || window.WindowState == WindowState.Minimized;
        CheckGlfw();
        if (_suspended)
        {
            _clock.Reset();
            return;
        }

        if (_clock.Remaining > TimeSpan.Zero)
            return;

        if (size != _viewportSize)
        {
            GL.Viewport(0, 0, size.X, size.Y);
            _viewportSize = size;
        }

        if (_depthActive != DepthTestingEnabled)
        {
            _depthActive = DepthTestingEnabled;
            if (_depthActive)
                GL.Enable(EnableCap.DepthTest);
            else
                GL.Disable(EnableCap.DepthTest);
        }

        var clear = ClearBufferMask.ColorBufferBit;
        if (_depthActive)
            clear |= ClearBufferMask.DepthBufferBit;
        GL.Clear(clear);
        Rendering?.Invoke(size.X, size.Y);
        window.Context.SwapBuffers();
        if (_clock.Presented() && ShowFrameStats)
        {
            string mode = FrameRateLimit switch
            {
                null => "VSync",
                0 => "Uncapped",
                int cap => $"Cap {cap}"
            };
            string instances = InstanceCounts is { } batch ? $" | Instances {batch.Submitted}/{batch.Total}" : "";
            string counts = DrawCounts is { } draws ? $" | Draws {draws.Submitted}/{draws.Total}" : "";
            string triangles = TriangleCounts is { } tris ? $" | Triangles {tris.Submitted}/{tris.FullDetail}" : "";
            window.Title = FormattableString.Invariant(
                $"{_title} | {Timing.FramesPerSecond:F1} FPS | {Timing.Delta.TotalMilliseconds:F2} ms | {mode}{instances}{counts}{triangles}");
        }
        CheckGlfw();
    }

    private static void CheckGlfw()
    {
        if (_glfwFailure is string message)
        {
            _glfwFailure = null;
            throw new InvalidOperationException(message);
        }
    }

    protected override void OnShutdown()
    {
        // OpenTK may have already thrown a more specific exception for the same error.
        _glfwFailure = null;
        try
        {
            if (_graphicsThread is not null)
                GraphicsShutdown?.Invoke();
        }
        finally
        {
            _graphicsThread = null;
            try
            {
                _input?.Release();
            }
            finally
            {
                _input = null;
                _window?.Dispose();
                _window = null;
            }
        }
        CheckGlfw();
    }
}

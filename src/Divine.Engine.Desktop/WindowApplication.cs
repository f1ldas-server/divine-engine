using Divine.Engine.Input;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using OpenTK.Windowing.Common;
using OpenTK.Windowing.Desktop;

namespace Divine.Engine.Desktop;

/// <summary>Runs a single resizable OpenGL window on the process main thread.</summary>
public sealed class WindowApplication : EngineApplication
{
    private readonly string _title;
    private readonly Vector2i _clientSize;
    private NativeWindow? _window;
    private Vector2i _viewportSize;
    private bool _suspended;
    private WindowInput? _input;

    /// <summary>Raised after native events and before presentation. Read the live state here.</summary>
    public event Action<InputState>? InputUpdated;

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
        _window = new NativeWindow(new NativeWindowSettings
        {
            Title = _title,
            ClientSize = _clientSize,
            WindowBorder = WindowBorder.Resizable,
            API = ContextAPI.OpenGL,
            APIVersion = new Version(3, 3),
            Profile = ContextProfile.Core,
            Flags = ContextFlags.ForwardCompatible,
            Vsync = VSyncMode.On
        });

        _input = new WindowInput(_window);
        _input.ApplyCursor(Cursor);
        GL.ClearColor(10f / 255f, 18f / 255f, 32f / 255f, 1f);
    }

    protected override void OnUpdate()
    {
        var window = _window!;
        var input = _input!;
        input.State.BeginUpdate();
        if (_suspended)
        {
            // A bounded wait avoids spinning and still observes external cancellation.
            window.ProcessEvents(0.1);
        }
        else
        {
            window.NewInputFrame();
            NativeWindow.ProcessWindowEvents(waitForEvents: false);
        }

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
        if (_suspended)
        {
            return;
        }

        if (size != _viewportSize)
        {
            GL.Viewport(0, 0, size.X, size.Y);
            _viewportSize = size;
        }

        GL.Clear(ClearBufferMask.ColorBufferBit);
        window.Context.SwapBuffers();
    }

    protected override void OnShutdown()
    {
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
}

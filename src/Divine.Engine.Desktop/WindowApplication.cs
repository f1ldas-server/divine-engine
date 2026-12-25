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

        GL.ClearColor(10f / 255f, 18f / 255f, 32f / 255f, 1f);
    }

    protected override void OnUpdate()
    {
        var window = _window!;
        if (_suspended)
        {
            // A bounded wait avoids spinning and still observes external cancellation.
            window.ProcessEvents(0.1);
        }
        else
        {
            NativeWindow.ProcessWindowEvents(waitForEvents: false);
        }

        if (window.IsExiting)
        {
            RequestStop();
            return;
        }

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
        _window?.Dispose();
        _window = null;
    }
}

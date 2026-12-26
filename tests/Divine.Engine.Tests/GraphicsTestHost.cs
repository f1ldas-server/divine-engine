using Divine.Engine.Desktop;
using OpenTK.Windowing.Desktop;

namespace Divine.Engine.Tests;

internal static class GraphicsTestHost
{
    public static void Run(WindowApplication window)
    {
        // VSTest invokes tests on worker threads. Keep each window on its creating
        // thread and restore the process-wide OpenTK check before other tests run.
        bool check = GLFWProvider.CheckForMainThread;
        try
        {
            GLFWProvider.CheckForMainThread = false;
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            window.Run(timeout.Token);
        }
        finally
        {
            GLFWProvider.CheckForMainThread = check;
        }
    }
}

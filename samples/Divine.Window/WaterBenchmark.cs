using System.Diagnostics;
using Divine.Engine;
using Divine.Engine.Desktop;
using OpenTK.Graphics.OpenGL4;

internal static class WaterBenchmark
{
    // Fixed work per frame. Finish the GPU before stopping the timer, excluding buffer swaps.
    public static void Run(EngineLogger logger)
    {
        const int warmup = 60, frames = 300;
        var app = new WindowApplication("Water benchmark", 1280, 720)
        {
            DepthTestingEnabled = true, FrameRateLimit = 0
        };
        var demo = new WaterDemo(app, true);
        var times = new double[frames];
        int frame = -warmup;
        app.Rendering += (width, height) =>
        {
            if (width != 1280 || height != 720)
                throw new InvalidOperationException("Keep the water benchmark at 1280 by 720 pixels.");
            GL.Finish();
            long start = Stopwatch.GetTimestamp();
            if (frame % 100 == 0)
                demo.Drop();
            // Three, three, four steps per three frames simulate exactly 60 frames per second.
            for (int i = 0; i < ((frame + warmup) % 3 == 2 ? 4 : 3); i++)
                demo.Step();
            demo.Draw(width, height);
            GL.Finish();
            if (frame >= 0)
                times[frame] = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            if (++frame != frames)
                return;
            if (GL.GetError() != ErrorCode.NoError)
                throw new InvalidOperationException("OpenGL reported an error during the water benchmark.");
            Array.Sort(times);
            logger.Write(LogLevel.Information,
                $"Water 1280x720 on {GL.GetString(StringName.Renderer)}, {frames} frames, 1000 PBF steps, " +
                $"mean {times.Average():F2} ms, median {times[149]:F2} ms, p95 {times[284]:F2} ms.");
            app.RequestStop();
        };
        app.GraphicsShutdown += demo.Dispose;
        app.Run();
        if (frame != frames)
            throw new InvalidOperationException("The water benchmark was interrupted.");
    }
}

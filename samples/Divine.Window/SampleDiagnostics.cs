using System.Runtime.InteropServices;
using Divine.Engine;

internal sealed class SampleDiagnostics
{
    private string? _logPath;
    private bool _fileUnavailable;
    private bool _reportedError;

    public int Run(Action<EngineLogger> launch)
    {
        var logger = new EngineLogger(entry => Console.Error.WriteLine(entry), WriteSessionLog);
        try
        {
            launch(logger);
            return 0;
        }
        catch (Exception error)
        {
            // Setup can fail before the application enters its lifecycle.
            if (!_reportedError)
                logger.Write(LogLevel.Error, "Sample startup failed.", error);

            if (OperatingSystem.IsWindows() && Environment.UserInteractive)
            {
                string location = _fileUnavailable || _logPath is null
                    ? "The session log could not be written."
                    : $"Session log: {_logPath}";
                MessageBoxW(0, $"{error.Message}\n\n{location}", "Divine Engine error", 0x10);
            }
            return 1;
        }
    }

    private void WriteSessionLog(LogEntry entry)
    {
        _reportedError |= entry.Level == LogLevel.Error;
        if (_fileUnavailable)
            return;

        try
        {
            if (_logPath is null)
            {
                string root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData,
                    Environment.SpecialFolderOption.Create);
                if (string.IsNullOrEmpty(root))
                    throw new IOException("No local application data directory is available.");

                string folder = Path.Combine(root, "Divine.Engine", "Logs");
                Directory.CreateDirectory(folder);
                string name = FormattableString.Invariant(
                    $"window-{entry.Timestamp:yyyyMMdd-HHmmss-fffffff}-{Environment.ProcessId}.log");
                _logPath = Path.Combine(folder, name);
            }

            // Only lifecycle events are logged. Close each write before entering native code.
            File.AppendAllText(_logPath, entry + Environment.NewLine);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or
            System.Security.SecurityException or NotSupportedException or ArgumentException)
        {
            _fileUnavailable = true;
            Console.Error.WriteLine($"[Warning] Session log unavailable. {error.Message}");
        }
    }

    // The Windows sample is a WinExe and may have no console.
    [DllImport("user32.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
    private static extern int MessageBoxW(nint owner, string text, string caption, uint type);
}

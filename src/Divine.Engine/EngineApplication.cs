namespace Divine.Engine;

/// <summary>Runs one application lifetime synchronously on the calling thread.</summary>
public abstract class EngineApplication
{
    private int _started;
    private volatile bool _stopRequested;

    /// <summary>Optional per-application diagnostics. The host owns the logger and its outputs.</summary>
    public EngineLogger? Logger { get; init; }

    /// <summary>
    /// Requests a graceful exit after the current callback returns.
    /// Safe to call repeatedly from any thread, including before Run.
    /// </summary>
    public void RequestStop() => _stopRequested = true;

    /// <summary>
    /// Initializes, updates until stopped or cancelled, then shuts down.
    /// A stop or cancellation observed before initialization skips all callbacks.
    /// </summary>
    /// <exception cref="InvalidOperationException">Run was already called on this instance.</exception>
    /// <exception cref="AggregateException">Both execution and shutdown failed, in that order.</exception>
    public void Run(CancellationToken cancellationToken = default)
    {
        if (Interlocked.Exchange(ref _started, 1) != 0)
        {
            throw new InvalidOperationException("Each engine application can run only once.");
        }

        if (_stopRequested || cancellationToken.IsCancellationRequested)
        {
            return;
        }

        string phase = "Initialization";
        Exception? executionFailure = null;
        try
        {
            Logger?.Write(LogLevel.Information, "Initializing application.");
            OnInitialize();
            phase = "Update";
            Logger?.Write(LogLevel.Information, "Application initialized.");
            while (!_stopRequested && !cancellationToken.IsCancellationRequested)
            {
                OnUpdate();
            }
        }
        catch (Exception error)
        {
            executionFailure = error;
            Logger?.Write(LogLevel.Error, $"{phase} failed.", error);
            throw;
        }
        finally
        {
            try
            {
                OnShutdown();
            }
            catch (Exception shutdownFailure)
            {
                Logger?.Write(LogLevel.Error, "Shutdown failed.", shutdownFailure);
                if (executionFailure is not null)
                    throw new AggregateException(executionFailure, shutdownFailure);

                throw;
            }
        }

        Logger?.Write(LogLevel.Information, "Application stopped cleanly.");
    }

    /// <summary>Acquire resources needed for this run.</summary>
    protected abstract void OnInitialize();

    /// <summary>Perform one update and return control to the loop.</summary>
    protected abstract void OnUpdate();

    /// <summary>
    /// Release acquired resources. Called once if initialization began,
    /// even if it failed before acquiring every resource.
    /// </summary>
    protected abstract void OnShutdown();
}

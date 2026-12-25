namespace Divine.Engine;

public enum LogLevel
{
    Debug, Information, Warning, Error
}

/// <summary>A diagnostic event with its original exception, if any.</summary>
public readonly record struct LogEntry(
    DateTimeOffset Timestamp, LogLevel Level, string Message, Exception? Exception)
{
    public override string ToString()
    {
        string header = FormattableString.Invariant($"{Timestamp:O} [{Level}] {Message}");
        return Exception is null ? header : $"{header}{Environment.NewLine}{Exception}";
    }
}

/// <summary>Delivers events synchronously. The caller owns the output resources.</summary>
public sealed class EngineLogger
{
    private readonly Action<LogEntry>[] _outputs;

    public EngineLogger(params Action<LogEntry>[] outputs)
    {
        ArgumentNullException.ThrowIfNull(outputs);
        if (outputs.Length == 0 || outputs.Any(output => output is null))
            throw new ArgumentException("Supply at least one valid log output.", nameof(outputs));

        _outputs = (Action<LogEntry>[])outputs.Clone();
    }

    public LogLevel MinimumLevel { get; init; } = LogLevel.Information;

    public void Write(LogLevel level, string message, Exception? exception = null)
    {
        if (level < MinimumLevel)
            return;

        var entry = new LogEntry(DateTimeOffset.UtcNow, level, message, exception);
        foreach (var output in _outputs)
        {
            try
            {
                output(entry);
            }
            catch (Exception)
            {
                // A failed output must not mask a callback failure or skip remaining outputs.
            }
        }
    }
}

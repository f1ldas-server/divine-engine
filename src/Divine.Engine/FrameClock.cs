namespace Divine.Engine;

/// <summary>Presentation statistics, independent of any simulation clock.</summary>
public readonly record struct FrameTiming(long FrameNumber, TimeSpan Delta, double FramesPerSecond);

/// <summary>Measures completed swaps using a monotonic clock.</summary>
internal sealed class FrameClock(TimeProvider time)
{
    private static readonly TimeSpan SamplePeriod = TimeSpan.FromMilliseconds(500);
    private long? _previous;
    private long _sampleStart;
    private long _intervals;
    private int? _limit;
    private TimeSpan _minimumInterval;

    public FrameTiming Current { get; private set; }

    // Null requests VSync from the host. Zero disables both forms of pacing.
    public int? Limit
    {
        get => _limit;
        set
        {
            if (value is < 0 or > 1000)
                throw new ArgumentOutOfRangeException(nameof(value), "Expected null or 0 to 1000 FPS.");
            if (_limit == value)
                return;

            _limit = value;
            _minimumInterval = value is > 0
                ? TimeSpan.FromTicks((TimeSpan.TicksPerSecond + value.Value - 1) / value.Value)
                : TimeSpan.Zero;
            Reset();
        }
    }

    public TimeSpan Remaining
    {
        get
        {
            if (_minimumInterval == TimeSpan.Zero || _previous is not long previous)
                return TimeSpan.Zero;

            var elapsed = time.GetElapsedTime(previous);
            return elapsed < _minimumInterval ? _minimumInterval - elapsed : TimeSpan.Zero;
        }
    }

    public void Reset()
    {
        _previous = null;
        _intervals = 0;
        Current = new FrameTiming(Current.FrameNumber, TimeSpan.Zero, 0);
    }

    // Returns true only when a new FPS sample is available.
    public bool Presented()
    {
        long now = time.GetTimestamp();
        long frame = Current.FrameNumber + 1;
        if (_previous is not long last)
        {
            _previous = _sampleStart = now;
            Current = new FrameTiming(frame, TimeSpan.Zero, 0);
            return false;
        }

        _previous = now;
        _intervals++;
        var elapsed = time.GetElapsedTime(_sampleStart, now);
        bool sampled = elapsed >= SamplePeriod;
        double fps = Current.FramesPerSecond;
        if (sampled)
        {
            fps = _intervals / elapsed.TotalSeconds;
            _sampleStart = now;
            _intervals = 0;
        }

        Current = new FrameTiming(frame, time.GetElapsedTime(last, now), fps);
        return sampled;
    }
}

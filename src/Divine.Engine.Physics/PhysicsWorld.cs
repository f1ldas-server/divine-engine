using BepuPhysics;
using BepuUtilities.Memory;

namespace Divine.Engine.Physics;

/// <summary>
/// A headless physics simulation advanced explicitly by its owner.
/// Use and dispose each world on a single thread.
/// </summary>
public sealed class PhysicsWorld : IDisposable
{
    private readonly BufferPool _pool;
    private bool _disposed;

    internal Simulation Simulation { get; }

    /// <summary>The positive interval the host chose for each step.</summary>
    public TimeSpan StepDuration { get; }

    /// <summary>The number of successfully completed steps.</summary>
    public long StepCount { get; private set; }

    public PhysicsWorld(TimeSpan stepDuration)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(stepDuration, TimeSpan.Zero);
        StepDuration = stepDuration;
        _pool = new BufferPool();
        try
        {
            Simulation = Simulation.Create(_pool, new ContactCallbacks(), new PoseCallbacks(),
                new SolveDescription(velocityIterationCount: 8, substepCount: 1));
        }
        catch
        {
            _pool.Clear();
            throw;
        }
    }

    /// <summary>Advance the simulation once using the configured interval.</summary>
    public void Step()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        Simulation.Timestep((float)StepDuration.TotalSeconds);
        StepCount++;
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        try
        {
            Simulation.Dispose();
        }
        finally
        {
            _pool.Clear();
        }
    }
}

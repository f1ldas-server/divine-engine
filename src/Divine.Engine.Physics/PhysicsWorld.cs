using System.Numerics;
using BepuPhysics;
using BepuUtilities;
using BepuUtilities.Memory;

namespace Divine.Engine.Physics;

/// <summary>
/// A headless physics simulation advanced explicitly by its owner.
/// Use and dispose each world on a single thread.
/// </summary>
public sealed class PhysicsWorld : IDisposable
{
    private readonly BufferPool _pool;

    internal Simulation Simulation { get; }
    internal bool IsDisposed { get; private set; }

    /// <summary>Number of live rigid bodies created through this world.</summary>
    public int BodyCount { get; private set; }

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

    /// <summary>Create a shapeless body at rest with the same moment of inertia around each axis.</summary>
    public RigidBody CreateDynamicBody(float mass, float momentOfInertia, Vector3 position = default)
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        float inverseMass = InvertPositive(mass, nameof(mass));
        float inverseMoment = InvertPositive(momentOfInertia, nameof(momentOfInertia));
        var inertia = new BodyInertia
        {
            InverseMass = inverseMass,
            InverseInertiaTensor = new Symmetric3x3 { XX = inverseMoment, YY = inverseMoment, ZZ = inverseMoment }
        };
        return AddBody(position, inertia, mass, momentOfInertia);
    }

    /// <summary>Create a shapeless body driven by prescribed velocities, unaffected by impulses.</summary>
    public RigidBody CreateKinematicBody(Vector3 position = default)
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        return AddBody(position, default, null, null);
    }

    private static float InvertPositive(float value, string name)
    {
        float inverse = 1f / value;
        if (!(inverse > 0) || !float.IsFinite(inverse))
            throw new ArgumentOutOfRangeException(name);
        return inverse;
    }

    private RigidBody AddBody(Vector3 position, BodyInertia inertia, float? mass, float? momentOfInertia)
    {
        RigidBody.ValidateVector(position, nameof(position));
        var description = new BodyDescription
        {
            Pose = new RigidPose(position, Quaternion.Identity),
            LocalInertia = inertia,
            // Free bodies must keep moving even when their prescribed speed is very small.
            Activity = new BodyActivityDescription(0)
        };
        var handle = Simulation.Bodies.Add(description);
        BodyCount++;
        return new RigidBody(this, handle, mass, momentOfInertia);
    }

    /// <summary>Remove a live body. Returns false for a removed body or one from another world.</summary>
    public bool RemoveBody(RigidBody body)
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        ArgumentNullException.ThrowIfNull(body);
        if (!body.RemoveFrom(this))
            return false;
        BodyCount--;
        return true;
    }

    /// <summary>Advance the simulation once using the configured interval.</summary>
    public void Step()
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        Simulation.Timestep((float)StepDuration.TotalSeconds);
        StepCount++;
    }

    public void Dispose()
    {
        if (IsDisposed)
            return;

        IsDisposed = true;
        BodyCount = 0;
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

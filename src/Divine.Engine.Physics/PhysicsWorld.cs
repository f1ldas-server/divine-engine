using System.Numerics;
using BepuPhysics;
using BepuPhysics.Collidables;
using BepuUtilities;
using BepuUtilities.Memory;

namespace Divine.Engine.Physics;

/// <summary>
/// A headless physics simulation advanced explicitly by its owner.
/// Use and dispose each world on a single thread.
/// </summary>
public sealed partial class PhysicsWorld : IDisposable
{
    private readonly BufferPool _pool;
    private readonly Dictionary<BodyHandle, RigidBody> _bodies = [];
    private readonly ContactTracker _tracker;
    private Vector3 _gravity;

    internal Simulation Simulation { get; }
    internal bool IsDisposed { get; private set; }

    /// <summary>Number of live rigid bodies created through this world.</summary>
    public int BodyCount => _bodies.Count;

    /// <summary>Touching points in current local coordinates. Copy to retain across steps or origin shifts.</summary>
    public IReadOnlyList<PhysicsContact> Contacts => _tracker.Contacts;

    /// <summary>Changes per pair in current local coordinates. Copy to retain across steps or origin shifts.</summary>
    public IReadOnlyList<ContactEvent> ContactEvents => _tracker.Events;

    /// <summary>The positive interval the host chose for each step.</summary>
    public TimeSpan StepDuration { get; }

    /// <summary>The number of successfully completed steps.</summary>
    public long StepCount { get; private set; }

    /// <summary>
    /// Uniform world-space acceleration in distance units per second squared. Defaults to zero.
    /// Changing it wakes resting bodies. Dynamic bodies respond on the next step.
    /// </summary>
    public Vector3 Gravity
    {
        get => _gravity;
        set
        {
            ObjectDisposedException.ThrowIf(IsDisposed, this);
            if (value == _gravity)
                return;

            // A finite acceleration can still overflow the velocity change for a long step.
            RigidBody.ValidateVector(value * (float)StepDuration.TotalSeconds, nameof(value));
            WakeForGravityChange();
            _gravity = value;
        }
    }

    public PhysicsWorld(TimeSpan stepDuration)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(stepDuration, TimeSpan.Zero);
        StepDuration = stepDuration;
        _tracker = new ContactTracker(_bodies);
        _pool = new BufferPool();
        try
        {
            Simulation = Simulation.Create(_pool, new ContactCallbacks(_tracker), new PoseCallbacks(this),
                new SolveDescription(velocityIterationCount: 8, substepCount: 1));
        }
        catch
        {
            _pool.Clear();
            throw;
        }
    }

    private void WakeForGravityChange()
    {
        var bodies = Simulation.Bodies;
        // Set zero is active. Each allocated set after it is a sleeping group of bodies.
        for (int i = 1; i < bodies.Sets.Length && bodies.ActiveSet.Count < BodyCount; i++)
            if (bodies.Sets[i].Allocated)
                Simulation.Awakener.AwakenSet(i);

        // Bepu checks for sleep before applying forces, including on the very next step.
        ref var active = ref bodies.ActiveSet;
        for (int i = 0; i < active.Count; i++)
        {
            active.Activity[i].SleepCandidate = false;
            active.Activity[i].TimestepsUnderThresholdCount = 0;
        }
    }

    /// <summary>
    /// Subtract the new origin's displacement from all bodies and published contact positions between steps.
    /// Use a small local displacement in physics units. This wakes bodies and refreshes query bounds,
    /// without advancing the simulation or changing velocities, orientations or joint offsets.
    /// </summary>
    public void ShiftOrigin(Vector3 displacement)
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        RigidBody.ValidateVector(displacement, nameof(displacement));
        if (displacement == Vector3.Zero)
            return;

        // Validate the entire translation before editing the first pose or published point.
        foreach (var body in _bodies.Values)
            RigidBody.ValidateVector(body.Position - displacement, nameof(displacement));
        _tracker.ShiftOrigin(displacement);
        foreach (var body in _bodies.Values)
            body.Position -= displacement;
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
        return AddBody(position, inertia, mass, new Vector3(momentOfInertia), null);
    }

    /// <summary>Create a dynamic body with local inertia determined by its shape and mass.</summary>
    public RigidBody CreateDynamicBody(float mass, CollisionShape shape, Vector3 position = default)
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        ArgumentNullException.ThrowIfNull(shape);
        InvertPositive(mass, nameof(mass));
        var inertia = shape.ComputeInertia(mass);
        var tensor = inertia.InverseInertiaTensor;
        var moments = new Vector3(InvertPositive(tensor.XX, nameof(shape)),
            InvertPositive(tensor.YY, nameof(shape)), InvertPositive(tensor.ZZ, nameof(shape)));
        return AddBody(position, inertia, mass, moments, shape);
    }

    /// <summary>Create a shapeless body driven by prescribed velocities, unaffected by impulses.</summary>
    public RigidBody CreateKinematicBody(Vector3 position = default)
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        return AddBody(position, default, null, null, null);
    }

    /// <summary>Create a collision surface that follows its prescribed motion.</summary>
    public RigidBody CreateKinematicBody(Vector3 position, CollisionShape shape)
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        ArgumentNullException.ThrowIfNull(shape);
        return AddBody(position, default, null, null, shape);
    }

    private static float InvertPositive(float value, string name)
    {
        float inverse = 1f / value;
        if (!(inverse > 0) || !float.IsFinite(inverse))
            throw new ArgumentOutOfRangeException(name);
        return inverse;
    }

    private RigidBody AddBody(Vector3 position, BodyInertia inertia, float? mass, Vector3? moments,
        CollisionShape? shape)
    {
        RigidBody.ValidateVector(position, nameof(position));
        var description = new BodyDescription
        {
            Pose = new RigidPose(position, Quaternion.Identity),
            LocalInertia = inertia,
            // Free bodies must keep moving even when their prescribed speed is very small.
            Activity = new BodyActivityDescription(0)
        };
        // Each body owns its registration, even when callers reuse the geometry.
        var index = shape?.Register(Simulation.Shapes) ?? default;
        BodyHandle handle;
        try
        {
            if (index.Exists)
            {
                // Include exact tangency in collision detection even when both bodies are at rest.
                description.Collidable = new CollidableDescription(index) { MinimumSpeculativeMargin = 1e-5f };
            }
            handle = Simulation.Bodies.Add(description);
        }
        catch
        {
            if (index.Exists)
                Simulation.Shapes.Remove(index);
            throw;
        }
        var body = new RigidBody(this, handle, mass, moments, shape);
        _bodies.Add(handle, body);
        return body;
    }

    /// <summary>Remove a live body. Returns false for a removed body or one from another world.</summary>
    public bool RemoveBody(RigidBody body)
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        ArgumentNullException.ThrowIfNull(body);
        RemoveAttachedConstraints(body);
        if (!body.RemoveFrom(this))
            return false;
        _bodies.Remove(body.Handle);
        return true;
    }

    /// <summary>Find the closest shaped body along a ray. Distance is in world units.</summary>
    public bool Raycast(Vector3 origin, Vector3 direction, float maxDistance, out RaycastHit hit,
        RigidBody? ignore = null)
    {
        var handler = Cast(origin, direction, maxDistance, ignore, collectAll: false);
        hit = handler.Closest;
        return hit.Body is not null;
    }

    /// <summary>Return one hit per intersected body, nearest first, in a caller-owned array.</summary>
    public RaycastHit[] RaycastAll(Vector3 origin, Vector3 direction, float maxDistance, RigidBody? ignore = null)
    {
        var handler = Cast(origin, direction, maxDistance, ignore, collectAll: true);
        return handler.SortedHits();
    }

    private RaycastHandler Cast(Vector3 origin, Vector3 direction, float maxDistance, RigidBody? ignore, bool collectAll)
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        RigidBody.ValidateVector(origin, nameof(origin));
        if (!(maxDistance > 0) || !float.IsFinite(maxDistance))
            throw new ArgumentOutOfRangeException(nameof(maxDistance));

        var unit = NormalizeDirection(direction, nameof(direction));
        var handler = new RaycastHandler(_bodies, ignore, collectAll);
        Simulation.RayCast(origin, unit, maxDistance, ref handler);
        return handler;
    }

    private static Vector3 NormalizeDirection(Vector3 direction, string name)
    {
        RigidBody.ValidateVector(direction, name);
        // Scale first so squaring large or tiny finite directions cannot overflow or underflow.
        float scale = MathF.Max(MathF.Abs(direction.X), MathF.Max(MathF.Abs(direction.Y), MathF.Abs(direction.Z)));
        if (scale == 0)
            throw new ArgumentOutOfRangeException(name);
        return Vector3.Normalize(direction / scale);
    }

    /// <summary>Advance the simulation once using the configured interval.</summary>
    public void Step()
    {
        ObjectDisposedException.ThrowIf(IsDisposed, this);
        _tracker.BeginStep();
        Simulation.Timestep((float)StepDuration.TotalSeconds);
        _tracker.Publish();
        StepCount++;
    }

    public void Dispose()
    {
        if (IsDisposed)
            return;

        IsDisposed = true;
        ConstraintCount = 0;
        _connections.Clear();
        _bodies.Clear();
        _tracker.Clear();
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

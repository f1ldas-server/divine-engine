using BepuPhysics;
using BepuPhysics.CollisionDetection;

namespace Divine.Engine.Physics;

/// <summary>Collects points on the simulation thread and publishes them after a successful step.</summary>
internal sealed class ContactTracker
{
    private readonly Dictionary<BodyHandle, RigidBody> _bodies = [];
    private readonly List<PhysicsContact> _pending = [];
    private readonly List<PhysicsContact> _contacts = [];
    private readonly List<ContactEvent> _events = [];
    private Dictionary<(RigidBody, RigidBody), PhysicsContact> _previous = [];
    private Dictionary<(RigidBody, RigidBody), PhysicsContact> _current = [];

    public IReadOnlyList<PhysicsContact> Contacts { get; }
    public IReadOnlyList<ContactEvent> Events { get; }

    public ContactTracker()
    {
        Contacts = _contacts.AsReadOnly();
        Events = _events.AsReadOnly();
    }

    public void Register(BodyHandle handle, RigidBody body) => _bodies.Add(handle, body);
    public void Unregister(BodyHandle handle) => _bodies.Remove(handle);

    public void BeginStep() => _pending.Clear();

    public void Collect<TManifold>(CollidablePair pair, ref TManifold manifold)
        where TManifold : unmanaged, IContactManifold<TManifold>
    {
        var first = pair.A.BodyHandle;
        var second = pair.B.BodyHandle;
        var a = _bodies[first];
        var b = _bodies[second];
        var origin = a.Position;
        bool swap = first.Value > second.Value;
        for (int i = 0; i < manifold.Count; i++)
        {
            manifold.GetContact(i, out var offset, out var normal, out float depth, out _);
            if (depth < 0)
                continue; // A speculative constraint can exist while the shapes are still apart.

            // Bepu offsets are relative to the first body and normals point back toward it.
            _pending.Add(swap
                ? new PhysicsContact(b, a, origin + offset, normal, depth)
                : new PhysicsContact(a, b, origin + offset, -normal, depth));
        }
    }

    public void Publish()
    {
        // Sleeping pairs are skipped by the narrow phase. Pose edits wake a body.
        foreach (var point in _contacts)
            if (point.BodyA.IsSleeping && point.BodyB.IsSleeping)
                _pending.Add(point);

        _contacts.Clear();
        _contacts.AddRange(_pending);
        _events.Clear();
        foreach (var point in _contacts)
        {
            // Wrapper identity keeps recycled Bepu handles from inheriting a previous pair's history.
            var pair = (point.BodyA, point.BodyB);
            if (!_current.TryGetValue(pair, out var deepest) || point.PenetrationDepth > deepest.PenetrationDepth)
                _current[pair] = point;
        }

        foreach (var (pair, contact) in _previous)
            if (!_current.ContainsKey(pair))
                _events.Add(new ContactEvent(ContactPhase.Ended, contact));

        foreach (var (pair, contact) in _current)
        {
            var phase = _previous.ContainsKey(pair) ? ContactPhase.Persisted : ContactPhase.Began;
            _events.Add(new ContactEvent(phase, contact));
        }

        _previous.Clear();
        (_previous, _current) = (_current, _previous);
    }

    public void Clear()
    {
        _bodies.Clear();
        _pending.Clear();
        _contacts.Clear();
        _events.Clear();
        _previous.Clear();
        _current.Clear();
    }
}

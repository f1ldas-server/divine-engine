using System.Numerics;
using BepuPhysics;
using BepuPhysics.CollisionDetection;

namespace Divine.Engine.Physics;

/// <summary>Collects points on the simulation thread and publishes them after a successful step.</summary>
internal sealed class ContactTracker
{
    private readonly IReadOnlyDictionary<BodyHandle, RigidBody> _bodies;
    private readonly List<PhysicsContact> _pending = [];
    private readonly List<PhysicsContact> _contacts = [];
    private readonly List<ContactEvent> _events = [];
    private Dictionary<(RigidBody, RigidBody), PhysicsContact> _previous = [];
    private Dictionary<(RigidBody, RigidBody), PhysicsContact> _current = [];

    public IReadOnlyList<PhysicsContact> Contacts { get; }
    public IReadOnlyList<ContactEvent> Events { get; }

    public ContactTracker(IReadOnlyDictionary<BodyHandle, RigidBody> bodies)
    {
        _bodies = bodies;
        Contacts = _contacts.AsReadOnly();
        Events = _events.AsReadOnly();
    }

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

    public void ShiftOrigin(Vector3 displacement)
    {
        foreach (var point in _contacts)
            RigidBody.ValidateVector(point.Position - displacement, nameof(displacement));
        foreach (var change in _events)
            RigidBody.ValidateVector(change.Contact.Position - displacement, nameof(displacement));

        PhysicsContact Shift(PhysicsContact point) => point with { Position = point.Position - displacement };
        for (int i = 0; i < _contacts.Count; i++)
            _contacts[i] = Shift(_contacts[i]);
        for (int i = 0; i < _events.Count; i++)
        {
            var change = _events[i];
            var point = Shift(change.Contact);
            _events[i] = change with { Contact = point };
            // Each active pair published its deepest point. Carry it into a possible Ended event.
            if (change.Phase != ContactPhase.Ended)
                _previous[(point.BodyA, point.BodyB)] = point;
        }
    }

    public void Clear()
    {
        _pending.Clear();
        _contacts.Clear();
        _events.Clear();
        _previous.Clear();
        _current.Clear();
    }
}

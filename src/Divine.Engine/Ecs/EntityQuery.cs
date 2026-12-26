using System.Collections;

namespace Divine.Engine.Ecs;

/// <summary>
/// A reusable component filter bound to one registry. Each enumeration reads current membership.
/// Use on the registry's owning thread. Result order is unspecified.
/// </summary>
public sealed class EntityQuery : IEnumerable<EntityId>
{
    private readonly EntityRegistry _registry;
    private readonly IComponentStore[] _required;
    private readonly IComponentStore[] _excluded;

    internal EntityQuery(EntityRegistry registry, IComponentStore[] required, IComponentStore[] excluded)
    {
        _registry = registry;
        _required = required;
        _excluded = excluded;
    }

    /// <summary>Require another component without changing the original query.</summary>
    public EntityQuery With<T>() where T : struct
    {
        var store = _registry.Components<T>();
        if (_excluded.Contains(store))
            throw new InvalidOperationException($"The query already excludes {typeof(T).Name}.");
        return _required.Contains(store) ? this : new(_registry, [.. _required, store], _excluded);
    }

    /// <summary>Exclude entities carrying this component without changing the original query.</summary>
    public EntityQuery Without<T>() where T : struct
    {
        var store = _registry.Components<T>();
        if (_required.Contains(store))
            throw new InvalidOperationException($"The query already requires {typeof(T).Name}.");
        return _excluded.Contains(store) ? this : new(_registry, _required, [.. _excluded, store]);
    }

    /// <summary>Check a full entity ID against this filter, including its registry and generation.</summary>
    public bool Matches(EntityId id) => Matches(id, null);

    private bool Matches(EntityId id, IComponentStore? source)
    {
        foreach (var store in _required)
            if (store != source && !store.Has(id))
                return false;
        foreach (var store in _excluded)
            if (store.Has(id))
                return false;
        return true;
    }

    /// <summary>Scan the smallest required store at the start of this pass.</summary>
    public Enumerator GetEnumerator() => new(this);
    IEnumerator<EntityId> IEnumerable<EntityId>.GetEnumerator() => GetEnumerator();
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    /// <summary>Iterates live IDs without copying the stores or allocating a result list.</summary>
    public struct Enumerator : IEnumerator<EntityId>
    {
        private readonly EntityQuery _query;
        private readonly IComponentStore _source;
        private long _version;
        private int _row;

        internal Enumerator(EntityQuery query)
        {
            _query = query;
            _version = query._registry.MembershipVersion;
            _source = query._required[0];
            foreach (var store in query._required)
                if (store.Count < _source.Count)
                    _source = store;
        }

        public EntityId Current { get; private set; }
        object IEnumerator.Current => Current;

        /// <summary>Changing membership in a filtered store invalidates this pass, including swap removal.</summary>
        public bool MoveNext()
        {
            if (_version != _query._registry.MembershipVersion)
            {
                CheckMembership(_query._required);
                CheckMembership(_query._excluded);
                _version = _query._registry.MembershipVersion;
            }

            while (_row < _source.Count)
            {
                var id = _source.OwnerAt(_row++);
                if (_query.Matches(id, _source))
                {
                    Current = id;
                    return true;
                }
            }
            return false;
        }

        private readonly void CheckMembership(IComponentStore[] stores)
        {
            foreach (var store in stores)
                if (store.LastMembershipChange > _version)
                    throw new InvalidOperationException(
                        "A queried component was added or removed. Snapshot the IDs before changing membership.");
        }

        public void Dispose() { }
        void IEnumerator.Reset() => throw new NotSupportedException();
    }
}

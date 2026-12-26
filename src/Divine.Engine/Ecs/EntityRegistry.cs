namespace Divine.Engine.Ecs;

/// <summary>
/// Issues entity IDs and owns their component stores and systems. Use a single owning thread per registry.
/// </summary>
public sealed class EntityRegistry
{
    private const int End = -1;
    private const int Occupied = -2;

    // Free slots form a linked list inside the slot table. Live slots never move when others are freed.
    private readonly record struct Slot(uint Generation, int NextFree);

    private static long _lastRegistryId;
    private readonly uint _registryId = checked((uint)Interlocked.Increment(ref _lastRegistryId));
    private readonly List<Slot> _slots = [];
    private readonly Dictionary<Type, IComponentStore> _stores = [];
    private int _freeHead = End;

    public EntityRegistry() => Systems = new SystemGroup(this);

    /// <summary>Systems that run when the host explicitly updates this registry's group.</summary>
    public SystemGroup Systems { get; }

    /// <summary>Number of currently live IDs.</summary>
    public int Count { get; private set; }

    internal IEnumerable<KeyValuePair<Type, IComponentStore>> ComponentStores => _stores;

    // Include entities without components. Snapshot numbering follows live slots, skipping holes.
    internal EntityId[] GetLiveEntities()
    {
        var entities = new EntityId[Count];
        int next = 0;
        for (int i = 0; i < _slots.Count; i++)
        {
            var slot = _slots[i];
            if (slot.NextFree == Occupied)
                entities[next++] = new EntityId(_registryId, i, slot.Generation);
        }
        return entities;
    }

    // A single sequence lets each query detect changes to any of its stores without a version array.
    internal long MembershipVersion { get; private set; }
    internal long RecordMembershipChange() => ++MembershipVersion;

    /// <summary>Build a reusable query for entities carrying this component type.</summary>
    public EntityQuery Query<T>() where T : struct => new(this, [Components<T>()], []);

    /// <summary>Build a reusable query for entities carrying both component types.</summary>
    public EntityQuery Query<TFirst, TSecond>() where TFirst : struct where TSecond : struct
    {
        var first = Components<TFirst>();
        var second = Components<TSecond>();
        return new(this, ReferenceEquals(first, second) ? [first] : [first, second], []);
    }

    /// <summary>Return this registry's shared store for the component type, creating it on first use.</summary>
    public ComponentStore<T> Components<T>() where T : struct
    {
        if (!_stores.TryGetValue(typeof(T), out var store))
        {
            store = new ComponentStore<T>(this);
            _stores.Add(typeof(T), store);
        }
        return (ComponentStore<T>)store;
    }

    /// <summary>Issue a fresh ID, reusing an available slot before growing the table.</summary>
    public EntityId Create()
    {
        int index = _freeHead;
        uint generation;
        if (index == End)
        {
            index = _slots.Count;
            generation = 1;
            _slots.Add(new Slot(generation, Occupied));
        }
        else
        {
            var slot = _slots[index];
            _freeHead = slot.NextFree;
            generation = slot.Generation + 1;
            _slots[index] = new Slot(generation, Occupied);
        }
        Count++;
        return new EntityId(_registryId, index, generation);
    }

    /// <summary>Return true only for the current occupant of a live slot in this registry.</summary>
    public bool IsAlive(EntityId id)
    {
        if (id.RegistryId != _registryId || (uint)id.Index >= (uint)_slots.Count)
            return false;

        var slot = _slots[id.Index];
        return slot.NextFree == Occupied && slot.Generation == id.Generation;
    }

    /// <summary>Remove all components and invalidate a live ID. Invalid IDs return false without changes.</summary>
    public bool Destroy(EntityId id)
    {
        if (!IsAlive(id))
            return false;

        // Remove components while this generation is still live, before the slot can be reused.
        foreach (var store in _stores.Values)
            store.Remove(id);

        // Retire an exhausted slot permanently so a generation can never wrap back to one.
        if (id.Generation == uint.MaxValue)
            _slots[id.Index] = new Slot(id.Generation, End);
        else
        {
            _slots[id.Index] = new Slot(id.Generation, _freeHead);
            _freeHead = id.Index;
        }
        Count--;
        return true;
    }
}

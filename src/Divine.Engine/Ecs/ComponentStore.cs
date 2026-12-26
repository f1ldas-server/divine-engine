namespace Divine.Engine.Ecs;

// Queries and registry cleanup need membership information but never the component values.
internal interface IComponentStore
{
    int Count { get; }
    long LastMembershipChange { get; }
    EntityId OwnerAt(int row);
    bool Has(EntityId id);
    bool Remove(EntityId id);
}

/// <summary>One component value of type T per live entity in the owning registry.</summary>
public sealed class ComponentStore<T> : IComponentStore where T : struct
{
    private const int PageSize = 1024;
    private readonly EntityRegistry _registry;
    private readonly List<EntityId> _owners = [];
    private readonly List<T> _values = [];

    // A sparse page maps entity slots to dense rows plus one. Zero denotes an absent component.
    private int[]?[] _pages = [];

    internal ComponentStore(EntityRegistry registry) => _registry = registry;

    /// <summary>Number of entities carrying this component type.</summary>
    public int Count => _values.Count;

    private long _lastMembershipChange;
    long IComponentStore.LastMembershipChange => _lastMembershipChange;
    EntityId IComponentStore.OwnerAt(int row) => _owners[row];

    /// <summary>Attach a value. Reject duplicate components and IDs that are not live here.</summary>
    public void Add(EntityId id, T value) => Write(id, value, replace: false);

    /// <summary>Attach a value or replace the current one. The entity must be live in this registry.</summary>
    public void Set(EntityId id, T value) => Write(id, value, replace: true);

    /// <summary>Check whether this exact ID has a component.</summary>
    public bool Has(EntityId id) => Find(id) >= 0;

    /// <summary>Read a copy. Throws if the ID has no component in this store.</summary>
    public T Get(EntityId id) => TryGet(id, out var value)
        ? value
        : throw new KeyNotFoundException($"{id} has no {typeof(T).Name} component in this registry.");

    /// <summary>Read a copy, returning false and the default value for an absent component.</summary>
    public bool TryGet(EntityId id, out T value)
    {
        int row = Find(id);
        value = row >= 0 ? _values[row] : default;
        return row >= 0;
    }

    /// <summary>Detach a component without destroying its entity. Missing components return false.</summary>
    public bool Remove(EntityId id)
    {
        int row = Find(id);
        if (row < 0)
            return false;

        // Fill the gap with the last row, then repair that entity's sparse entry.
        int last = Count - 1;
        if (row != last)
        {
            EntityId moved = _owners[last];
            _owners[row] = moved;
            _values[row] = _values[last];
            _pages[moved.Index / PageSize]![moved.Index % PageSize] = row + 1;
        }
        _owners.RemoveAt(last);
        _values.RemoveAt(last);
        _pages[id.Index / PageSize]![id.Index % PageSize] = 0;
        _lastMembershipChange = _registry.RecordMembershipChange();
        return true;
    }

    private int Find(EntityId id)
    {
        if (!_registry.IsAlive(id))
            return -1;

        int page = id.Index / PageSize;
        if (page >= _pages.Length || _pages[page] is not { } entries)
            return -1;

        int row = entries[id.Index % PageSize] - 1;
        return row >= 0 && _owners[row] == id ? row : -1;
    }

    private void Write(EntityId id, T value, bool replace)
    {
        if (!_registry.IsAlive(id))
            throw new ArgumentException("The entity must be live in this registry.", nameof(id));

        int page = id.Index / PageSize;
        if (page >= _pages.Length)
            Array.Resize(ref _pages, Math.Max(page + 1, _pages.Length * 2));
        var entries = _pages[page] ??= new int[PageSize];
        int offset = id.Index % PageSize;
        int row = entries[offset] - 1;
        if (row >= 0)
        {
            if (!replace)
                throw new InvalidOperationException($"{id} already has a {typeof(T).Name} component.");
            _values[row] = value;
            return;
        }

        _owners.EnsureCapacity(Count + 1);
        _values.EnsureCapacity(Count + 1);
        _owners.Add(id);
        _values.Add(value);
        entries[offset] = Count;
        _lastMembershipChange = _registry.RecordMembershipChange();
    }
}

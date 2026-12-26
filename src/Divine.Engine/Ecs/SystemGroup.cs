namespace Divine.Engine.Ecs;

/// <summary>One synchronous operation on a registry and its components.</summary>
public interface IEcsSystem
{
    /// <summary>Apply one simulation step on the registry's owning thread.</summary>
    void Update(EntityRegistry registry, TimeSpan deltaTime);
}

/// <summary>Runs a registry's systems in registration order on its owning thread.</summary>
public sealed class SystemGroup
{
    private readonly EntityRegistry _registry;
    private readonly List<IEcsSystem> _systems = [];
    private bool _updating;

    internal SystemGroup(EntityRegistry registry) => _registry = registry;

    /// <summary>Number of registered systems.</summary>
    public int Count => _systems.Count;

    /// <summary>Append a system between updates. The same instance can appear only once.</summary>
    public void Add(IEcsSystem system)
    {
        ArgumentNullException.ThrowIfNull(system);
        RequireIdle();
        if (IndexOf(system) >= 0)
            throw new InvalidOperationException("This system is already registered.");

        _systems.Add(system);
    }

    /// <summary>Remove this instance between updates. Return false if it was absent.</summary>
    public bool Remove(IEcsSystem system)
    {
        ArgumentNullException.ThrowIfNull(system);
        RequireIdle();
        int index = IndexOf(system);
        if (index < 0)
            return false;

        _systems.RemoveAt(index);
        return true;
    }

    /// <summary>
    /// Run each system once with the same nonnegative simulation interval.
    /// A failure stops this pass and propagates to the caller. Earlier writes remain visible.
    /// </summary>
    public void Update(TimeSpan deltaTime)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(deltaTime, TimeSpan.Zero);
        RequireIdle();
        _updating = true;
        try
        {
            foreach (var system in _systems)
                system.Update(_registry, deltaTime);
        }
        finally
        {
            _updating = false;
        }
    }

    private int IndexOf(IEcsSystem system)
    {
        // Separate system instances may compare equal but hold independent state.
        for (int i = 0; i < _systems.Count; i++)
            if (ReferenceEquals(_systems[i], system))
                return i;
        return -1;
    }

    private void RequireIdle()
    {
        if (_updating)
            throw new InvalidOperationException("Cannot change or re-enter a system group during an update.");
    }
}

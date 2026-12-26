using System.Runtime.ExceptionServices;

namespace Divine.Engine.Ecs;

/// <summary>One synchronous operation on a registry and its components.</summary>
public interface IEcsSystem
{
    /// <summary>Apply one simulation step on the registry's owning thread.</summary>
    void Update(EntityRegistry registry, TimeSpan deltaTime);
}

/// <summary>Optional setup and cleanup for a system that needs resources across updates.</summary>
public interface IEcsSystemLifecycle : IEcsSystem
{
    /// <summary>Acquire resources after prerequisites and before the first update.</summary>
    void Initialize(EntityRegistry registry);

    /// <summary>Release resources before prerequisites shut down. Allow for partial initialization.</summary>
    void Shutdown(EntityRegistry registry);
}

/// <summary>Runs a registry's systems on its owning thread, respecting explicit dependencies.</summary>
public sealed class SystemGroup
{
    // Keep graph identity separate from any value equality implemented by a system.
    private sealed class Registration(IEcsSystem system)
    {
        public IEcsSystem System { get; } = system;
        public List<Registration> Dependents { get; } = [];
        public int Index { get; set; }
    }

    private readonly EntityRegistry _registry;
    private readonly List<Registration> _systems = [];
    private IEcsSystem[]? _schedule;
    private int _lifecycleCount;
    private bool _busy;

    internal SystemGroup(EntityRegistry registry) => _registry = registry;

    /// <summary>Number of registered systems.</summary>
    public int Count => _systems.Count;

    /// <summary>True after successful initialization until shutdown starts.</summary>
    public bool IsInitialized { get; private set; }

    /// <summary>Append a system outside an active lifetime. The same instance can appear only once.</summary>
    public void Add(IEcsSystem system)
    {
        ArgumentNullException.ThrowIfNull(system);
        RequireEditable();
        if (Find(system) is not null)
            throw new InvalidOperationException("This system is already registered.");

        _systems.Add(new Registration(system));
        if (system is IEcsSystemLifecycle)
            _lifecycleCount++;
        _schedule = null;
    }

    /// <summary>Remove this instance and all its dependencies outside an active lifetime.</summary>
    public bool Remove(IEcsSystem system)
    {
        ArgumentNullException.ThrowIfNull(system);
        RequireEditable();
        var entry = Find(system);
        if (entry is null)
            return false;

        _systems.Remove(entry);
        if (system is IEcsSystemLifecycle)
            _lifecycleCount--;
        foreach (var other in _systems)
            other.Dependents.Remove(entry);
        _schedule = null;
        return true;
    }

    /// <summary>
    /// Run prerequisite before system on every update. Both instances must already be registered.
    /// Return false for a duplicate rule. Reject cycles without changing the existing schedule.
    /// </summary>
    public bool AddDependency(IEcsSystem system, IEcsSystem prerequisite)
    {
        RequireEditable();
        var after = RequireRegistered(system, nameof(system));
        var before = RequireRegistered(prerequisite, nameof(prerequisite));
        if (before.Dependents.Contains(after))
            return false;

        before.Dependents.Add(after);
        try
        {
            _schedule = BuildSchedule();
        }
        catch
        {
            before.Dependents.Remove(after);
            throw;
        }

        return true;
    }

    /// <summary>Remove a direct ordering rule between registered systems. Return false if absent.</summary>
    public bool RemoveDependency(IEcsSystem system, IEcsSystem prerequisite)
    {
        RequireEditable();
        var after = RequireRegistered(system, nameof(system));
        var before = RequireRegistered(prerequisite, nameof(prerequisite));
        if (!before.Dependents.Remove(after))
            return false;

        _schedule = null;
        return true;
    }

    /// <summary>
    /// Start a lifetime in schedule order. Repeated calls are harmless.
    /// Membership and dependencies stay fixed until Shutdown.
    /// </summary>
    public void Initialize()
    {
        RequireIdle();
        if (IsInitialized)
            return;

        _schedule ??= BuildSchedule();
        _busy = true;
        int entered = 0;
        try
        {
            foreach (var system in _schedule)
            {
                // Include a partially initialized system in reverse cleanup.
                entered++;
                if (system is IEcsSystemLifecycle lifecycle)
                    lifecycle.Initialize(_registry);
            }
            IsInitialized = true;
        }
        catch (Exception startup)
        {
            var failures = ShutdownReverse(_schedule, entered);
            if (failures is not null)
                throw new AggregateException([startup, .. failures]);
            throw;
        }
        finally
        {
            _busy = false;
        }
    }

    /// <summary>
    /// Run each system once with the same nonnegative simulation interval.
    /// Groups with lifecycle callbacks initialize automatically before the first update.
    /// Among systems whose prerequisites have run, the earliest registration runs first.
    /// A failure stops this pass and propagates to the caller. Earlier writes remain visible.
    /// </summary>
    public void Update(TimeSpan deltaTime)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(deltaTime, TimeSpan.Zero);
        RequireIdle();
        if (_lifecycleCount != 0 && !IsInitialized)
            Initialize();
        _schedule ??= BuildSchedule();
        _busy = true;
        try
        {
            foreach (var system in _schedule)
                system.Update(_registry, deltaTime);
        }
        finally
        {
            _busy = false;
        }
    }

    /// <summary>
    /// End the current lifetime in reverse schedule order, attempting every cleanup even on failure.
    /// Registrations and entity data remain available for another lifetime.
    /// </summary>
    public void Shutdown()
    {
        RequireIdle();
        if (!IsInitialized)
            return;

        _busy = true;
        IsInitialized = false;
        try
        {
            var schedule = _schedule!;
            var failures = ShutdownReverse(schedule, schedule.Length);
            if (failures is null)
                return;
            if (failures.Count == 1)
                ExceptionDispatchInfo.Throw(failures[0]);
            throw new AggregateException(failures);
        }
        finally
        {
            _busy = false;
        }
    }

    private List<Exception>? ShutdownReverse(IEcsSystem[] schedule, int entered)
    {
        List<Exception>? failures = null;
        for (int i = entered - 1; i >= 0; i--)
        {
            if (schedule[i] is not IEcsSystemLifecycle lifecycle)
                continue;
            try
            {
                lifecycle.Shutdown(_registry);
            }
            catch (Exception failure)
            {
                (failures ??= []).Add(failure);
            }
        }
        return failures;
    }

    private Registration? Find(IEcsSystem system)
    {
        foreach (var entry in _systems)
            if (ReferenceEquals(entry.System, system))
                return entry;
        return null;
    }

    private Registration RequireRegistered(IEcsSystem system, string parameter)
    {
        ArgumentNullException.ThrowIfNull(system, parameter);
        return Find(system) ?? throw new ArgumentException("System is not registered in this group.", parameter);
    }

    // Kahn's algorithm with a unique registration index as the ready queue priority.
    // Only adding a dependency can produce a cycle. Never run a partial order.
    private IEcsSystem[] BuildSchedule()
    {
        var order = new IEcsSystem[Count];
        bool hasDependencies = false;
        for (int i = 0; i < Count; i++)
        {
            _systems[i].Index = i;
            order[i] = _systems[i].System;
            hasDependencies |= _systems[i].Dependents.Count != 0;
        }
        if (!hasDependencies)
            return order;

        var remaining = new int[Count];
        foreach (var entry in _systems)
            foreach (var dependent in entry.Dependents)
                remaining[dependent.Index]++;

        var ready = new PriorityQueue<Registration, int>();
        foreach (var entry in _systems)
            if (remaining[entry.Index] == 0)
                ready.Enqueue(entry, entry.Index);

        int next = 0;
        while (ready.TryDequeue(out var entry, out _))
        {
            order[next++] = entry.System;
            foreach (var dependent in entry.Dependents)
                if (--remaining[dependent.Index] == 0)
                    ready.Enqueue(dependent, dependent.Index);
        }

        if (next != Count)
            throw new InvalidOperationException("This dependency would create a cycle between systems.");
        return order;
    }

    private void RequireEditable()
    {
        RequireIdle();
        if (IsInitialized)
            throw new InvalidOperationException("Shut down the system group before changing its schedule.");
    }

    private void RequireIdle()
    {
        if (_busy)
            throw new InvalidOperationException("Cannot change or re-enter a system group during a callback.");
    }
}

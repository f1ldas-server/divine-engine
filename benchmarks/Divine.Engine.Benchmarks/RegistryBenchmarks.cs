using BenchmarkDotNet.Attributes;
using Divine.Engine.Ecs;

namespace Divine.Engine.Benchmarks;

[MemoryDiagnoser]
[MedianColumn]
public class RegistryBenchmarks
{
    internal readonly record struct Position(int X, int Y);
    internal readonly record struct Velocity(int X, int Y);
    internal readonly record struct Paused;

    [Params(10_000, 100_000)]
    public int EntityCount { get; set; }

    private readonly EntityRegistrySerializer _serializer = new EntityRegistrySerializer()
        .Register<Position>("position").Register<Velocity>("velocity").Register<Paused>("paused");
    private EntityRegistry _world = null!;
    private EntityId[] _ids = null!;
    private ComponentStore<Position> _positions = null!;
    private ComponentStore<Velocity> _velocities = null!;
    private ComponentStore<Paused> _paused = null!;
    private EntityQuery _all = null!;
    private EntityQuery _moving = null!;
    private SumSystem _sum = null!;
    private byte[] _snapshot = null!;
    private int _revision;

    [GlobalSetup(Targets = [nameof(CreateEntities), nameof(ReplaceEntities), nameof(ReadPositions),
        nameof(WritePositions), nameof(QueryAll), nameof(QueryMoving), nameof(ScheduledStep), nameof(Serialize)])]
    public void Setup()
    {
        _world = new EntityRegistry();
        _ids = new EntityId[EntityCount];
        _positions = _world.Components<Position>();
        _velocities = _world.Components<Velocity>();
        _paused = _world.Components<Paused>();
        _revision = 0;
        for (int i = 0; i < EntityCount; i++)
            Populate(i);

        _all = _world.Query<Position>();
        _moving = _world.Query<Position, Velocity>().Without<Paused>();
        _sum = new SumSystem(_all, _positions);
        var move = new MoveSystem(_moving, _positions, _velocities);
        _world.Systems.Add(_sum);
        _world.Systems.Add(move);
        _world.Systems.AddDependency(_sum, move);
        _world.Systems.Initialize();
    }

    [GlobalSetup(Target = nameof(Deserialize))]
    public void PrepareSnapshot()
    {
        Setup();
        using var buffer = new MemoryStream();
        _serializer.Serialize(_world, buffer);
        _snapshot = buffer.ToArray();
    }

    [GlobalCleanup]
    public void Cleanup() => _world.Systems.Shutdown();

    private void Populate(int i)
    {
        var id = _ids[i] = _world.Create();
        _positions.Add(id, new Position(i, -i));
        if (i % 2 == 0)
            _velocities.Add(id, new Velocity(1, -1));
        if (i % 8 == 0)
            _paused.Add(id, default);
    }

    [Benchmark]
    public EntityRegistry CreateEntities()
    {
        var registry = new EntityRegistry();
        for (int i = 0; i < EntityCount; i++)
            registry.Create();
        return registry;
    }

    [Benchmark]
    public int ReplaceEntities()
    {
        // Recreate each row immediately to keep the workload identical across invocations.
        for (int i = 0; i < _ids.Length; i++)
        {
            _world.Destroy(_ids[i]);
            Populate(i);
        }
        return _world.Count;
    }

    [Benchmark]
    public long ReadPositions()
    {
        long sum = 0;
        foreach (var id in _ids)
            sum += _positions.Get(id).X;
        return sum;
    }

    [Benchmark]
    public void WritePositions()
    {
        int revision = ++_revision;
        for (int i = 0; i < _ids.Length; i++)
            _positions.Set(_ids[i], new Position(i, revision));
    }

    [Benchmark]
    public int QueryAll() => CountMatches(_all);

    [Benchmark]
    public int QueryMoving() => CountMatches(_moving);

    private static int CountMatches(EntityQuery query)
    {
        int count = 0;
        foreach (var id in query)
            count++;
        return count;
    }

    [Benchmark]
    public long ScheduledStep()
    {
        _world.Systems.Update(TimeSpan.FromSeconds(1));
        return _sum.Total;
    }

    [Benchmark]
    public long Serialize()
    {
        using var buffer = new MemoryStream();
        _serializer.Serialize(_world, buffer);
        return buffer.Length;
    }

    [Benchmark]
    public EntityRegistry Deserialize()
    {
        using var buffer = new MemoryStream(_snapshot, writable: false);
        return _serializer.Deserialize(buffer);
    }

    internal Position ReadPosition(int index) => _positions.Get(_ids[index]);
    internal EntityId FirstId => _ids[0];

    private sealed class MoveSystem(EntityQuery moving, ComponentStore<Position> positions,
        ComponentStore<Velocity> velocities) : IEcsSystem
    {
        public void Update(EntityRegistry registry, TimeSpan deltaTime)
        {
            foreach (var id in moving)
            {
                var p = positions.Get(id);
                var v = velocities.Get(id);
                positions.Set(id, new Position(p.X + v.X, p.Y + v.Y));
            }
        }
    }

    private sealed class SumSystem(EntityQuery all, ComponentStore<Position> positions) : IEcsSystem
    {
        public long Total { get; private set; }

        public void Update(EntityRegistry registry, TimeSpan deltaTime)
        {
            long total = 0;
            foreach (var id in all)
                total += positions.Get(id).X;
            Total = total;
        }
    }
}

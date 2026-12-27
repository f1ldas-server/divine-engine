using BenchmarkDotNet.Attributes;
using Divine.Engine.Ecs;

namespace Divine.Engine.Benchmarks;

[MemoryDiagnoser]
[MedianColumn]
public class SystemBenchmarks
{
    [Params(8, 64)]
    public int SystemCount { get; set; }

    private SystemGroup _group = null!;
    private int _value;

    [GlobalSetup(Targets = [nameof(BuildChain), nameof(StartAndStop)])]
    public void Setup() => _group = BuildChain();

    [GlobalSetup(Target = nameof(CachedUpdate))]
    public void PrepareUpdate()
    {
        Setup();
        _group.Initialize();
    }

    [GlobalCleanup]
    public void Cleanup() => _group.Shutdown();

    [Benchmark]
    public SystemGroup BuildChain()
    {
        var group = new EntityRegistry().Systems;
        var previous = new Counter(this, 1);
        group.Add(previous);
        for (int i = 2; i <= SystemCount; i++)
        {
            var next = new Counter(this, i);
            group.Add(next);
            group.AddDependency(previous, next);
            previous = next;
        }
        return group;
    }

    [Benchmark]
    public int CachedUpdate()
    {
        _value = 0;
        _group.Update(TimeSpan.Zero);
        return _value;
    }

    [Benchmark]
    public int StartAndStop()
    {
        _value = 0;
        _group.Initialize();
        _group.Shutdown();
        return _value;
    }

    // Feed the callback order into the result without allocating a trace in the timed path.
    private sealed class Counter(SystemBenchmarks owner, int index) : IEcsSystemLifecycle
    {
        public void Initialize(EntityRegistry registry) => Record(index);
        public void Update(EntityRegistry registry, TimeSpan deltaTime) => Record(index);
        public void Shutdown(EntityRegistry registry) => Record(-index);
        private void Record(int value) => owner._value = unchecked(owner._value * 31 + value);
    }
}

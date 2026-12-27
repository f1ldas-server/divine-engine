using static Divine.Engine.Benchmarks.RegistryBenchmarks;

namespace Divine.Engine.Benchmarks;

// CI checks the meaning of each workload, never a machine-dependent time or allocation limit.
internal static class WorkloadChecks
{
    public static void Run()
    {
        foreach (int count in new[] { 10_000, 100_000 })
        {
            var suite = new RegistryBenchmarks { EntityCount = count };
            suite.PrepareSnapshot();
            try
            {
                VerifyRegistry(suite);
            }
            finally
            {
                suite.Cleanup();
            }
        }

        foreach (int count in new[] { 8, 64 })
        {
            var suite = new SystemBenchmarks { SystemCount = count };
            suite.Setup();
            try
            {
                int forward = 0;
                for (int i = count; i > 0; i--)
                    forward = unchecked(forward * 31 + i);
                int both = forward;
                for (int i = 1; i <= count; i++)
                    both = unchecked(both * 31 - i);
                Check(suite.BuildChain().Count == count, "system registration");
                Check(suite.StartAndStop() == both && suite.StartAndStop() == both, "startup and shutdown");
                suite.PrepareUpdate();
                Check(suite.CachedUpdate() == forward && suite.CachedUpdate() == forward, "cached schedule");
                Console.WriteLine($"Verified dependency order and lifecycle for {count} systems.");
            }
            finally
            {
                suite.Cleanup();
            }
        }
    }

    private static void VerifyRegistry(RegistryBenchmarks suite)
    {
        int count = suite.EntityCount;
        int moving = count * 3 / 8;
        long initial = (long)count * (count - 1) / 2;
        Check(suite.CreateEntities().Count == count, "creation");
        long bytes = suite.Serialize();
        var copy = suite.Deserialize();
        Check(copy.Count == count && copy.Query<Position, Velocity>().Without<Paused>().Count() == moving,
            "snapshot membership");
        Check(copy.Query<Position>().Sum(id => (long)copy.Components<Position>().Get(id).X) == initial,
            "snapshot values");

        for (int pass = 1; pass <= 2; pass++)
        {
            var previous = suite.FirstId;
            Check(suite.ReplaceEntities() == count && suite.FirstId != previous, "slot reuse");
            Check(suite.QueryAll() == count && suite.QueryMoving() == moving, "query membership");
            Check(suite.ReadPositions() == initial, "position reads");
            Check(suite.ScheduledStep() == initial + moving, "movement and sum");
            Check(suite.ReadPosition(0).X == 0 && suite.ReadPosition(1).X == 1 && suite.ReadPosition(2).X == 3,
                "paused, stationary and moving positions");
            suite.WritePositions();
            for (int i = 0; i < count; i++)
                Check(suite.ReadPosition(i) == new Position(i, pass), "position writes");
        }
        Console.WriteLine($"Verified {count} entities, {moving} moving, {bytes} snapshot bytes.");
    }

    private static void Check(bool passed, string operation)
    {
        if (!passed)
            throw new InvalidOperationException($"ECS workload check failed for {operation}.");
    }
}

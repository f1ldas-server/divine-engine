using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Environments;
using BenchmarkDotNet.Jobs;
using BenchmarkDotNet.Running;
using Divine.Engine.Benchmarks;
using Perfolizer.Horology;
using Perfolizer.Mathematics.OutlierDetection;

if (args is ["--verify"])
{
    WorkloadChecks.Run();
    return 0;
}

var job = Job.Default
    .WithPowerPlan(PowerPlan.UserPowerPlan)
    .WithLaunchCount(1)
    .WithWarmupCount(4)
    .WithIterationCount(7)
    .WithIterationTime(TimeInterval.FromMilliseconds(200))
    .WithUnrollFactor(1)
    .WithOutlierMode(OutlierMode.DontRemove)
    .WithId("ECS");
var config = ManualConfig.Create(DefaultConfig.Instance).AddJob(job);
var summaries = BenchmarkSwitcher.FromAssembly(typeof(RegistryBenchmarks).Assembly)
    .Run(args.Length == 0 ? ["--filter", "*"] : args, config).ToArray();

if (summaries.Length == 0 && !args.Contains("--list") && !args.Contains("--help"))
    return 1;
return summaries.Any(summary => summary.HasCriticalValidationErrors ||
    summary.Reports.Any(report => !report.Success)) ? 1 : 0;

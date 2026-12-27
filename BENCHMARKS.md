# ECS benchmarks

The [benchmark project](benchmarks/Divine.Engine.Benchmarks/Divine.Engine.Benchmarks.csproj) measures the public ECS API without a window or GPU. Run these commands from the engine root with the .NET 10 SDK.

```sh
# Check results and callback order without measuring time
dotnet run --project benchmarks/Divine.Engine.Benchmarks -c Release -- --verify

# Measure all 24 cases
dotnet run --project benchmarks/Divine.Engine.Benchmarks -c Release

# Measure only the two scheduled updates
dotnet run --project benchmarks/Divine.Engine.Benchmarks -c Release -- --filter "*ScheduledStep*"
```

Use an idle machine without a debugger. Save the Markdown, CSV or HTML files from `BenchmarkDotNet.Artifacts/results/` before rerunning a suite. CI runs only the [correctness checks](benchmarks/Divine.Engine.Benchmarks/WorkloadChecks.cs).

## Windows baseline

One full run took 113 seconds on an Intel Core i5-13420H with Windows 11, .NET SDK 10.0.405 and .NET 10.0.16 x64 RyuJIT. The engine code matches revision `b5fd072`. The [runner](benchmarks/Divine.Engine.Benchmarks/Program.cs) uses [BenchmarkDotNet 0.15.8](https://www.nuget.org/packages/BenchmarkDotNet/0.15.8) and keeps the [current power plan](https://benchmarkdotnet.org/articles/samples/IntroPowerPlan.html). Each case has one launch, four warmup iterations and seven measured iterations targeting 200 ms each, with an unroll factor of one and all outliers retained.

Each time is the median for **one whole batch**. Bytes are managed allocations per batch from MemoryDiagnoser. A dash means no managed allocations were reported. These figures exclude setup and do not measure peak memory or game frame time.

### Registry

The [registry workloads](benchmarks/Divine.Engine.Benchmarks/RegistryBenchmarks.cs) start with a position on every entity, velocity on every second entity and a paused marker on every eighth entity, starting at index zero. Filtering for velocity and excluding paused entities leaves 3,750 or 37,500 movers.

| Method | 10,000 entities (µs) | Bytes | 100,000 entities (µs) | Bytes |
| --- | ---: | ---: | ---: | ---: |
| CreateEntities | 91.34 | 262,694 | 633.12 | 2,098,218 |
| ReplaceEntities | 628.22 | — | 6,844.18 | — |
| ReadPositions | 65.38 | — | 662.42 | — |
| WritePositions | 50.93 | — | 487.59 | — |
| QueryAll | 43.01 | — | 431.72 | — |
| QueryMoving | 79.23 | — | 475.33 | — |
| ScheduledStep | 284.30 | — | 2,823.78 | — |
| Serialize | 10,895.71 | 1,776,906 | 34,544.69 | 22,107,764 |
| Deserialize | 27,523.10 | 3,607,804 | 121,019.71 | 33,234,996 |

- Creation builds a fresh registry with bare entities. Replacement destroys and immediately repopulates each entity in an existing registry, reusing storage.
- Reads sum the X coordinates by entity ID. Writes replace every position. Both queries count matches using prebuilt filters.
- A scheduled step moves each matching entity once, then sums X across every position. The group is already initialized.
- Serialization writes JSON to a new memory stream. Deserialization loads a new registry from prepared bytes. The snapshots were 482,805 and 5,027,805 bytes respectively. Neither operation includes disk access.

### Systems

The [system workloads](benchmarks/Divine.Engine.Benchmarks/SystemBenchmarks.cs) use a chain whose execution order reverses registration order. Each callback contributes to a checksum so the checks can detect ordering errors.

| Method | 8 systems (ns) | Bytes | 64 systems (ns) | Bytes |
| --- | ---: | ---: | ---: | ---: |
| BuildChain | 1,291.00 | 3,344 | 44,900.10 | 48,216 |
| CachedUpdate | 12.94 | — | 87.81 | — |
| StartAndStop | 41.24 | — | 292.16 | — |

Building a chain includes creating the registry, registering systems and validating each dependency. A cached update dispatches one update on an initialized group. Start and stop measures initialization and reverse shutdown together on a prebuilt group.

## Comparing runs

BenchmarkDotNet flagged iterations shorter than 100 ms for both replacement cases and one serialization case. Snapshot times and the 64-system cached update also varied across iterations. Repeat runs on the same hardware, runtime and power settings before drawing conclusions about small differences. The baseline provides a starting point for comparisons without setting pass or fail thresholds.

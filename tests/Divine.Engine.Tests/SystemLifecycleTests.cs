using Divine.Engine.Ecs;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Divine.Engine.Tests;

[TestClass]
public sealed class SystemLifecycleTests
{
    private sealed class SystemWithHooks(
        Action<EntityRegistry>? initialize = null,
        Action<EntityRegistry>? update = null,
        Action<EntityRegistry>? shutdown = null) : IEcsSystemLifecycle
    {
        public void Initialize(EntityRegistry registry) => initialize?.Invoke(registry);
        public void Update(EntityRegistry registry, TimeSpan deltaTime) => update?.Invoke(registry);
        public void Shutdown(EntityRegistry registry) => shutdown?.Invoke(registry);
    }

    private sealed class PlainSystem(Action update) : IEcsSystem
    {
        public void Update(EntityRegistry registry, TimeSpan deltaTime) => update();
    }

    [TestMethod]
    public void StartsInDependencyOrderAndStopsInReverseOncePerLifetime()
    {
        var registry = new EntityRegistry();
        var systems = registry.Systems;
        var calls = new List<string>();
        SystemWithHooks Create(string name) => new(
            owner => { Assert.AreSame(registry, owner); calls.Add("start " + name); },
            _ => calls.Add("run " + name),
            owner => { Assert.AreSame(registry, owner); calls.Add("stop " + name); });
        var reader = Create("reader");
        var writer = Create("writer");
        var middle = new PlainSystem(() => calls.Add("run middle"));
        systems.Add(reader);
        systems.Add(middle);
        systems.Add(writer);
        systems.AddDependency(reader, middle);
        systems.AddDependency(middle, writer);

        systems.Shutdown();
        systems.Initialize();
        systems.Initialize();
        Assert.IsTrue(systems.IsInitialized);
        systems.Update(TimeSpan.Zero);
        systems.Update(TimeSpan.Zero);
        systems.Shutdown();
        systems.Shutdown();

        Assert.IsFalse(systems.IsInitialized);
        CollectionAssert.AreEqual(new[]
        {
            "start writer", "start reader",
            "run writer", "run middle", "run reader",
            "run writer", "run middle", "run reader",
            "stop reader", "stop writer"
        }, calls);
    }

    [TestMethod]
    public void AutomaticStartupValidatesTimeFirstAndRestartPreservesEntitiesAndComponents()
    {
        var registry = new EntityRegistry();
        var id = registry.Create();
        var values = registry.Components<int>();
        values.Add(id, 0);
        var systems = registry.Systems;
        int starts = 0;
        var system = new SystemWithHooks(_ => starts++, _ => values.Set(id, values.Get(id) + 1));
        systems.Add(system);
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => systems.Update(TimeSpan.FromTicks(-1)));
        Assert.AreEqual(0, starts);

        systems.Update(TimeSpan.Zero);
        Assert.IsTrue(systems.IsInitialized);
        systems.Shutdown();
        systems.Update(TimeSpan.Zero);
        systems.Shutdown();
        Assert.AreEqual(2, starts);
        Assert.AreEqual(2, values.Get(id));
        Assert.IsTrue(systems.Remove(system));

        var plain = new PlainSystem(() => { });
        systems.Add(plain);
        systems.Update(TimeSpan.Zero);
        Assert.IsFalse(systems.IsInitialized);
        Assert.IsTrue(systems.Remove(plain));
    }

    [TestMethod]
    public void FailedStartupCleansTheEnteredPrefixIncludingTheFailingSystemAndAllowsRetry()
    {
        var systems = new EntityRegistry().Systems;
        var calls = new List<string>();
        var failure = new InvalidOperationException("Partial setup.");
        var broken = new SystemWithHooks(_ => throw failure, shutdown: _ => calls.Add("stop broken"));
        systems.Add(new SystemWithHooks(_ => calls.Add("start first"), shutdown: _ => calls.Add("stop first")));
        systems.Add(broken);
        systems.Add(new SystemWithHooks(_ => calls.Add("start last"), _ => calls.Add("update"),
            _ => calls.Add("stop last")));

        var thrown = Assert.ThrowsExactly<InvalidOperationException>(() => systems.Update(TimeSpan.Zero));
        Assert.AreSame(failure, thrown);
        Assert.IsFalse(systems.IsInitialized);
        systems.Shutdown();
        CollectionAssert.AreEqual(new[] { "start first", "stop broken", "stop first" }, calls);

        calls.Clear();
        Assert.IsTrue(systems.Remove(broken));
        systems.Update(TimeSpan.Zero);
        systems.Shutdown();
        CollectionAssert.AreEqual(new[] { "start first", "start last", "update", "stop last", "stop first" }, calls);
    }

    [TestMethod]
    public void StartupFailurePrecedesCleanupFailuresInReverseOrder()
    {
        var systems = new EntityRegistry().Systems;
        var startup = new InvalidOperationException("Startup");
        var first = new InvalidOperationException("First cleanup");
        var second = new InvalidOperationException("Second cleanup");
        systems.Add(new SystemWithHooks(shutdown: _ => throw first));
        systems.Add(new SystemWithHooks(_ => throw startup, shutdown: _ => throw second));
        var failure = Assert.ThrowsExactly<AggregateException>(systems.Initialize);
        CollectionAssert.AreEqual(new[] { startup, second, first }, failure.InnerExceptions);
        Assert.IsFalse(systems.IsInitialized);
        systems.Shutdown();
    }

    [TestMethod]
    public void ShutdownAttemptsAllCallbacksAndDoesNotRepeatFailedCleanup()
    {
        var systems = new EntityRegistry().Systems;
        var first = new InvalidOperationException("First cleanup");
        var last = new InvalidOperationException("Last cleanup");
        int cleanups = 0;
        var broken = new SystemWithHooks(shutdown: _ => throw last);
        systems.Add(new SystemWithHooks(shutdown: _ => throw first));
        systems.Add(new SystemWithHooks(shutdown: _ => cleanups++));
        systems.Add(broken);
        systems.Initialize();
        var failure = Assert.ThrowsExactly<AggregateException>(systems.Shutdown);
        CollectionAssert.AreEqual(new[] { last, first }, failure.InnerExceptions);
        systems.Shutdown();
        Assert.AreEqual(1, cleanups);

        Assert.IsTrue(systems.Remove(broken));
        systems.Initialize();
        Assert.AreSame(first, Assert.ThrowsExactly<InvalidOperationException>(systems.Shutdown));
        Assert.AreEqual(2, cleanups);
        Assert.IsFalse(systems.IsInitialized);
    }

    [TestMethod]
    public void CallbacksRejectReentryAndScheduleIsFixedUntilShutdown()
    {
        var systems = new EntityRegistry().Systems;
        var plain = new PlainSystem(() => { });
        int checks = 0;
        void CheckCallback(EntityRegistry registry)
        {
            checks++;
            Assert.IsLessThanOrEqualTo(3, checks);
            Assert.ThrowsExactly<InvalidOperationException>(systems.Initialize);
            Assert.ThrowsExactly<InvalidOperationException>(systems.Shutdown);
            Assert.ThrowsExactly<InvalidOperationException>(() => systems.Update(TimeSpan.Zero));
            Assert.ThrowsExactly<InvalidOperationException>(() => systems.Remove(plain));
        }

        var owner = new SystemWithHooks(CheckCallback, CheckCallback, CheckCallback);
        systems.Add(owner);
        systems.Add(plain);
        systems.Initialize();
        Assert.ThrowsExactly<InvalidOperationException>(() => systems.Add(new SystemWithHooks()));
        Assert.ThrowsExactly<InvalidOperationException>(() => systems.Remove(plain));
        Assert.ThrowsExactly<InvalidOperationException>(() => systems.AddDependency(owner, plain));
        Assert.ThrowsExactly<InvalidOperationException>(() => systems.RemoveDependency(owner, plain));
        systems.Update(TimeSpan.Zero);
        systems.Shutdown();
        Assert.AreEqual(3, checks);
        Assert.IsTrue(systems.AddDependency(owner, plain));
    }

    [TestMethod]
    public void FailedUpdateCanBeRetriedWithoutRestartingOrAffectingAnotherGroup()
    {
        var first = new EntityRegistry();
        var second = new EntityRegistry();
        var starts = new List<EntityRegistry>();
        var stops = new List<EntityRegistry>();
        var error = new InvalidOperationException("Update failed.");
        int attempts = 0;
        var shared = new SystemWithHooks(starts.Add, owner =>
        {
            if (owner == first && ++attempts == 1)
                throw error;
        }, stops.Add);
        first.Systems.Add(shared);
        second.Systems.Add(shared);
        Assert.AreSame(error, Assert.ThrowsExactly<InvalidOperationException>(
            () => first.Systems.Update(TimeSpan.Zero)));
        Assert.IsTrue(first.Systems.IsInitialized);
        Assert.IsFalse(second.Systems.IsInitialized);
        first.Systems.Update(TimeSpan.Zero);
        second.Systems.Update(TimeSpan.Zero);
        second.Systems.Shutdown();
        Assert.IsTrue(first.Systems.IsInitialized);
        first.Systems.Shutdown();
        Assert.AreEqual(2, attempts);
        CollectionAssert.AreEqual(new[] { first, second }, starts);
        CollectionAssert.AreEqual(new[] { second, first }, stops);
    }

    private sealed class Host(SystemGroup systems) : EngineApplication
    {
        protected override void OnInitialize() => systems.Initialize();
        protected override void OnUpdate()
        {
            RequestStop();
            systems.Update(TimeSpan.Zero);
        }
        protected override void OnShutdown() => systems.Shutdown();
    }

    [TestMethod]
    public void ApplicationShutdownPreservesBothUpdateAndCleanupErrors()
    {
        var systems = new EntityRegistry().Systems;
        var update = new InvalidOperationException("Update");
        var cleanup = new InvalidOperationException("Cleanup");
        systems.Add(new SystemWithHooks(update: _ => throw update, shutdown: _ => throw cleanup));
        var failure = Assert.ThrowsExactly<AggregateException>(() => new Host(systems).Run());
        CollectionAssert.AreEqual(new[] { update, cleanup }, failure.InnerExceptions);
        Assert.IsFalse(systems.IsInitialized);
    }
}

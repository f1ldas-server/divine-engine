using Divine.Engine.Ecs;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Divine.Engine.Tests;

[TestClass]
public sealed class SystemGroupTests
{
    private readonly record struct Position(double X);
    private readonly record struct Velocity(double X);

    private sealed class MoveSystem(EntityId id) : IEcsSystem
    {
        public void Update(EntityRegistry registry, TimeSpan deltaTime)
        {
            var positions = registry.Components<Position>();
            var velocities = registry.Components<Velocity>();
            if (positions.TryGet(id, out var position) && velocities.TryGet(id, out var velocity))
                positions.Set(id, new Position(position.X + velocity.X * deltaTime.TotalSeconds));
        }
    }

    private sealed record Callback(Action<EntityRegistry, TimeSpan> Run) : IEcsSystem
    {
        public void Update(EntityRegistry registry, TimeSpan deltaTime) => Run(registry, deltaTime);
    }

    [TestMethod]
    public void LaterSystemsSeeWritesInTheSameStepAndReceiveTheSuppliedInterval()
    {
        var registry = new EntityRegistry();
        var id = registry.Create();
        registry.Components<Position>().Add(id, new(1));
        registry.Components<Velocity>().Add(id, new(4));
        var samples = new List<(double X, TimeSpan Step)>();
        registry.Systems.Add(new MoveSystem(id));
        registry.Systems.Add(new Callback((entities, step) =>
        {
            Assert.AreSame(registry, entities);
            samples.Add((entities.Components<Position>().Get(id).X, step));
        }));

        var quarter = TimeSpan.FromMilliseconds(250);
        registry.Systems.Update(quarter);
        registry.Systems.Update(TimeSpan.Zero);
        registry.Systems.Update(quarter * 2);

        CollectionAssert.AreEqual(new[] { (2d, quarter), (2d, TimeSpan.Zero), (4d, quarter * 2) }, samples);
    }

    [TestMethod]
    public void RegistriesRunIndependentlyAndReusedSlotsDoNotRetargetSystems()
    {
        var registry = new EntityRegistry();
        var other = new EntityRegistry();
        var id = registry.Create();
        var peer = other.Create();
        other.Components<Position>().Add(peer, new(10));
        other.Components<Velocity>().Add(peer, new(1));
        other.Systems.Add(new MoveSystem(peer));

        EntityId replacement = default;
        registry.Systems.Add(new Callback((entities, _) =>
        {
            Assert.IsTrue(entities.Destroy(id));
            replacement = entities.Create();
            entities.Components<Position>().Add(replacement, new(3));
            entities.Components<Velocity>().Add(replacement, new(4));
        }));
        registry.Systems.Add(new MoveSystem(id));
        registry.Systems.Update(TimeSpan.FromSeconds(1));

        Assert.AreEqual(id.Index, replacement.Index);
        Assert.AreEqual(new Position(3), registry.Components<Position>().Get(replacement));
        Assert.AreEqual(new Position(10), other.Components<Position>().Get(peer));
        other.Systems.Update(TimeSpan.FromSeconds(1));
        Assert.AreEqual(new Position(11), other.Components<Position>().Get(peer));
    }

    [TestMethod]
    public void MembershipUsesInstanceIdentityAndReaddingAppends()
    {
        var systems = new EntityRegistry().Systems;
        var calls = new List<int>();
        var first = new Callback((_, _) => calls.Add(1));
        var equal = first with { };
        var second = new Callback((_, _) => calls.Add(2));
        systems.Add(first);
        systems.Add(second);
        Assert.ThrowsExactly<InvalidOperationException>(() => systems.Add(first));
        Assert.IsFalse(systems.Remove(equal));
        systems.Add(equal);
        Assert.IsTrue(systems.Remove(first));
        Assert.IsFalse(systems.Remove(first));
        systems.Add(first);

        Assert.AreEqual(3, systems.Count);
        systems.Update(TimeSpan.Zero);
        CollectionAssert.AreEqual(new[] { 2, 1, 1 }, calls);
    }

    [TestMethod]
    public void EmptyUpdatesAreSafeAndInvalidArgumentsDoNotRunSystems()
    {
        var systems = new EntityRegistry().Systems;
        systems.Update(TimeSpan.Zero);
        Assert.ThrowsExactly<ArgumentNullException>(() => systems.Add(null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => systems.Remove(null!));
        Assert.AreEqual(0, systems.Count);
        systems.Add(new Callback((_, _) => Assert.Fail("Unexpected callback.")));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => systems.Update(TimeSpan.FromTicks(-1)));
    }

    [TestMethod]
    public void ReentryAndMembershipChangesAreRejectedWithoutInterruptingThePass()
    {
        var systems = new EntityRegistry().Systems;
        int attempts = 0;
        int calls = 0;
        var last = new Callback((_, _) => calls++);
        systems.Add(new Callback((_, step) =>
        {
            attempts++;
            Assert.AreEqual(1, attempts, "A recursive update reached the first system.");
            Assert.ThrowsExactly<InvalidOperationException>(() => systems.Update(step));
            Assert.ThrowsExactly<InvalidOperationException>(() => systems.Remove(last));
            Assert.ThrowsExactly<InvalidOperationException>(() => systems.Add(last with { }));
        }));
        systems.Add(last);

        systems.Update(TimeSpan.Zero);
        Assert.AreEqual(1, calls);
        Assert.AreEqual(2, systems.Count);
        Assert.IsTrue(systems.Remove(last));
    }

    [TestMethod]
    public void FailureStopsThePassPreservesWritesAndAllowsRecovery()
    {
        var registry = new EntityRegistry();
        var failure = new InvalidOperationException("System failed.");
        var broken = new Callback((_, _) => throw failure);
        int observed = 0;
        registry.Systems.Add(new Callback((entities, _) => entities.Create()));
        registry.Systems.Add(broken);
        registry.Systems.Add(new Callback((entities, _) => observed = entities.Count));

        var thrown = Assert.ThrowsExactly<InvalidOperationException>(() => registry.Systems.Update(TimeSpan.Zero));
        Assert.AreSame(failure, thrown);
        Assert.AreEqual(1, registry.Count);
        Assert.AreEqual(0, observed);
        Assert.IsTrue(registry.Systems.Remove(broken));
        registry.Systems.Update(TimeSpan.Zero);
        Assert.AreEqual(2, observed);
    }
}

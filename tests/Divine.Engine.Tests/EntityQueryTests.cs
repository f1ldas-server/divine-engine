using Divine.Engine.Ecs;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Divine.Engine.Tests;

[TestClass]
public sealed class EntityQueryTests
{
    private readonly record struct Position(double X);
    private readonly record struct Velocity(double X);
    private readonly record struct Active;
    private readonly record struct Paused;
    private readonly record struct Hidden;

    [TestMethod]
    public void ReusableQueriesCombineRequiredAndExcludedComponentsWithoutChangingTheOriginal()
    {
        var registry = new EntityRegistry();
        var positions = registry.Query<Position>();
        var moving = positions.With<Velocity>();
        var visible = moving.With<Active>().Without<Paused>().Without<Hidden>();
        Assert.IsFalse(visible.Any());

        var ids = Enumerable.Range(0, 6).Select(_ => registry.Create()).ToArray();
        foreach (var id in ids)
        {
            if (id != ids[0]) registry.Components<Position>().Add(id, default);
            if (id != ids[1]) registry.Components<Velocity>().Add(id, default);
            if (id != ids[2]) registry.Components<Active>().Add(id, default);
        }
        registry.Components<Paused>().Add(ids[3], default);
        registry.Components<Hidden>().Add(ids[4], default);

        CollectionAssert.AreEquivalent(ids[1..], positions.ToArray());
        CollectionAssert.AreEquivalent(ids[2..], moving.ToArray());
        CollectionAssert.AreEqual(new[] { ids[5] }, visible.ToArray());
        foreach (var id in ids)
            Assert.AreEqual(id == ids[5], visible.Matches(id));

        registry.Components<Paused>().Remove(ids[3]);
        registry.Components<Active>().Set(ids[2], default);
        registry.Components<Velocity>().Remove(ids[5]);
        CollectionAssert.AreEquivalent(new[] { ids[2], ids[3] }, visible.ToArray());
    }

    [TestMethod]
    public void DuplicateTermsAreHarmlessAndContradictoryTermsAreRejected()
    {
        var registry = new EntityRegistry();
        var id = registry.Create();
        registry.Components<Position>().Add(id, default);
        var query = registry.Query<Position, Position>().Without<Paused>().Without<Paused>();
        Assert.ThrowsExactly<InvalidOperationException>(() => query.Without<Position>());
        Assert.ThrowsExactly<InvalidOperationException>(() => query.With<Paused>());
        CollectionAssert.AreEqual(new[] { id }, query.ToArray());
    }

    [TestMethod]
    public void MatchesChecksRegistryAndGenerationAcrossDestructionAndReuse()
    {
        var registry = new EntityRegistry();
        var query = registry.Query<Position>();
        var stale = registry.Create();
        var positions = registry.Components<Position>();
        positions.Add(stale, default);
        var other = new EntityRegistry();
        var foreign = other.Create();
        other.Components<Position>().Add(foreign, default);
        Assert.IsFalse(query.Matches(EntityId.None));
        Assert.IsFalse(query.Matches(foreign));
        Assert.IsTrue(query.Matches(stale));

        registry.Destroy(stale);
        var fresh = registry.Create();
        Assert.AreEqual(stale.Index, fresh.Index);
        Assert.IsFalse(query.Any());
        positions.Set(fresh, default);
        Assert.IsFalse(query.Matches(stale));
        Assert.IsTrue(query.Matches(fresh));
        CollectionAssert.AreEqual(new[] { fresh }, query.ToArray());
    }

    [TestMethod]
    public void IteratorsAreIndependentAndAllowValueWritesAndUnrelatedMembershipChanges()
    {
        var registry = new EntityRegistry();
        var positions = registry.Components<Position>();
        var query = registry.Query<Position>();
        for (int i = 0; i < 3; i++)
            positions.Add(registry.Create(), new(i));

        int pairs = 0;
        foreach (var id in query)
        {
            positions.Set(id, new(positions.Get(id).X + 1));
            registry.Components<Active>().Add(id, default);
            foreach (var other in query)
                if (id != other)
                    pairs++;
            registry.Components<Active>().Remove(id);
        }

        Assert.AreEqual(6, pairs);
        Assert.AreEqual(6d, query.Sum(id => positions.Get(id).X));
    }

    [TestMethod]
    public void ChangesToAnyFilteredStoreInvalidateThePassEvenIfCountsRecover()
    {
        var registry = new EntityRegistry();
        var query = registry.Query<Position, Velocity>().Without<Paused>();
        var id = registry.Create();
        var positions = registry.Components<Position>();
        var velocities = registry.Components<Velocity>();
        positions.Add(id, default);
        velocities.Add(id, default);
        velocities.Add(registry.Create(), default);

        void CheckChange(Action change)
        {
            var iterator = query.GetEnumerator();
            Assert.IsTrue(iterator.MoveNext());
            change();
            Assert.ThrowsExactly<InvalidOperationException>(() => iterator.MoveNext());
        }

        CheckChange(() =>
        {
            velocities.Remove(id);
            velocities.Add(id, default);
        });
        CheckChange(() => registry.Components<Paused>().Set(id, default));
        Assert.IsFalse(query.Any());
        registry.Components<Paused>().Remove(id);
        CheckChange(() => registry.Destroy(id));
        Assert.IsFalse(query.Any());
    }

    [TestMethod]
    public void SnapshotAllowsDestructiveChangesAcrossSparsePagesAndDenseRowMoves()
    {
        var registry = new EntityRegistry();
        var query = registry.Query<Position, Velocity>();
        var positions = registry.Components<Position>();
        var velocities = registry.Components<Velocity>();
        var expected = new List<EntityId>();
        for (int i = 0; i < 100_000; i++)
        {
            var id = registry.Create();
            if (i % 2 == 0) positions.Add(id, new(i));
            if (i % 3 == 0) velocities.Add(id, default);
            if (i % 6 == 0) expected.Add(id);
        }

        var snapshot = query.ToArray();
        Assert.HasCount(expected.Count, snapshot);
        Assert.IsTrue(expected.ToHashSet().SetEquals(snapshot));
        foreach (var id in snapshot)
            Assert.IsTrue(registry.Destroy(id));

        Assert.IsFalse(query.Any());
        Assert.AreEqual(100_000 - snapshot.Length, registry.Count);
        foreach (var id in registry.Query<Velocity>())
            positions.Set(id, new(id.Index));
        Assert.AreEqual(velocities.Count, query.Count());
    }

    private sealed class MoveSystem(EntityRegistry owner) : IEcsSystem
    {
        private readonly EntityQuery _moving = owner.Query<Position, Velocity>().Without<Paused>();

        public void Update(EntityRegistry registry, TimeSpan deltaTime)
        {
            var positions = registry.Components<Position>();
            var velocities = registry.Components<Velocity>();
            foreach (var id in _moving)
                positions.Set(id, new(positions.Get(id).X + velocities.Get(id).X * deltaTime.TotalSeconds));
        }
    }

    [TestMethod]
    public void SystemUsesTheSameQueryAsEntitiesEnterAndLeaveTheFilter()
    {
        var registry = new EntityRegistry();
        registry.Systems.Add(new MoveSystem(registry));
        var a = registry.Create();
        var b = registry.Create();
        var positions = registry.Components<Position>();
        positions.Add(a, new(1));
        positions.Add(b, new(10));
        registry.Components<Velocity>().Add(a, new(4));
        registry.Systems.Update(TimeSpan.FromMilliseconds(250));
        registry.Components<Paused>().Add(a, default);
        registry.Components<Velocity>().Add(b, new(-2));
        registry.Systems.Update(TimeSpan.FromSeconds(1));
        Assert.AreEqual(new Position(2), positions.Get(a));
        Assert.AreEqual(new Position(8), positions.Get(b));
    }
}

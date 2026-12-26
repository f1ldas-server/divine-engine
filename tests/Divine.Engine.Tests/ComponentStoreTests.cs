using Divine.Engine.Ecs;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Divine.Engine.Tests;

[TestClass]
public sealed class ComponentStoreTests
{
    private record struct Position(int X, int Y);
    private readonly record struct Velocity(int X, int Y);
    private readonly record struct Label(string Text);

    [TestMethod]
    public void StoresAreSharedPerTypeAndIsolatedPerRegistry()
    {
        var registry = new EntityRegistry();
        var other = new EntityRegistry();
        var id = registry.Create();
        var peer = other.Create();
        var positions = registry.Components<Position>();
        var velocities = registry.Components<Velocity>();
        Assert.AreSame(positions, registry.Components<Position>());
        Assert.AreNotSame(positions, other.Components<Position>());

        positions.Add(id, new(3, 5));
        velocities.Add(id, new(-1, 0));
        other.Components<Position>().Add(peer, new(9, 7));
        Assert.AreEqual(new Position(3, 5), registry.Components<Position>().Get(id));
        Assert.AreEqual(new Velocity(-1, 0), velocities.Get(id));
        Assert.AreEqual(new Position(9, 7), other.Components<Position>().Get(peer));
        Assert.IsTrue(velocities.Remove(id));
        Assert.IsFalse(velocities.Remove(id));
        Assert.IsTrue(positions.Has(id));
        Assert.IsTrue(registry.IsAlive(id));
        Assert.AreEqual(0, velocities.Count);
        Assert.AreEqual(1, positions.Count);
    }

    [TestMethod]
    public void DefaultValueIsDistinctFromMissingAndDuplicateAddKeepsTheOriginal()
    {
        var registry = new EntityRegistry();
        var id = registry.Create();
        var positions = registry.Components<Position>();
        Assert.IsFalse(positions.TryGet(id, out var missing));
        Assert.AreEqual(default(Position), missing);
        Assert.ThrowsExactly<KeyNotFoundException>(() => positions.Get(id));

        positions.Add(id, default);
        Assert.IsTrue(positions.Has(id));
        Assert.IsTrue(positions.TryGet(id, out var present));
        Assert.AreEqual(default(Position), present);
        Assert.ThrowsExactly<InvalidOperationException>(() => positions.Add(id, new(1, 2)));
        Assert.AreEqual(default(Position), positions.Get(id));
        Assert.AreEqual(1, positions.Count);
    }

    [TestMethod]
    public void SetAttachesOrUpdatesAndReadsReturnCopies()
    {
        var registry = new EntityRegistry();
        var id = registry.Create();
        var positions = registry.Components<Position>();
        positions.Set(id, new(8, 1));
        var copy = positions.Get(id);
        copy.X = 12;
        Assert.AreEqual(new Position(8, 1), positions.Get(id));
        positions.Set(id, copy);
        Assert.AreEqual(new Position(12, 1), positions.Get(id));
        Assert.AreEqual(1, positions.Count);
        Assert.IsTrue(positions.Remove(id));
        positions.Add(id, new(9, 3));
        Assert.AreEqual(new Position(9, 3), positions.Get(id));
    }

    [TestMethod]
    public void InvalidIdsCannotReadOrChangeAnotherOccupantsData()
    {
        var registry = new EntityRegistry();
        var stale = registry.Create();
        var positions = registry.Components<Position>();
        positions.Add(stale, new(2, 4));
        Assert.IsTrue(registry.Destroy(stale));
        var replacement = registry.Create();
        Assert.AreEqual(stale.Index, replacement.Index);
        Assert.IsFalse(positions.Has(replacement));
        positions.Add(replacement, new(6, 8));

        var other = new EntityRegistry();
        other.Destroy(other.Create());
        var foreign = other.Create();
        Assert.AreEqual(replacement.Generation, foreign.Generation);
        foreach (var invalid in new[] { EntityId.None, stale, foreign })
        {
            Assert.IsFalse(positions.Has(invalid));
            Assert.IsFalse(positions.TryGet(invalid, out _));
            Assert.IsFalse(positions.Remove(invalid));
            Assert.ThrowsExactly<KeyNotFoundException>(() => positions.Get(invalid));
            Assert.ThrowsExactly<ArgumentException>(() => positions.Add(invalid, default));
            Assert.ThrowsExactly<ArgumentException>(() => positions.Set(invalid, default));
            Assert.IsFalse(registry.Destroy(invalid));
            Assert.AreEqual(new Position(6, 8), positions.Get(replacement));
            Assert.AreEqual(1, positions.Count);
        }
    }

    [TestMethod]
    public void DestroyClearsEveryAttachedTypeAndPreservesMovedRows()
    {
        var registry = new EntityRegistry();
        var a = registry.Create();
        var b = registry.Create();
        var c = registry.Create();
        var labels = registry.Components<Label>();
        var velocities = registry.Components<Velocity>();
        labels.Add(a, new("alpha"));
        labels.Add(b, new("beta"));
        labels.Add(c, new("gamma"));
        velocities.Add(b, new(2, 7));
        velocities.Add(a, new(9, 3));

        Assert.IsTrue(registry.Destroy(b));
        Assert.AreEqual(2, labels.Count);
        Assert.AreEqual(1, velocities.Count);
        Assert.AreEqual("gamma", labels.Get(c).Text);
        Assert.AreEqual(new Velocity(9, 3), velocities.Get(a));
        var replacement = registry.Create();
        Assert.IsFalse(labels.Has(replacement));
        Assert.IsFalse(velocities.Has(replacement));
        Assert.IsTrue(registry.Destroy(a));
        Assert.AreEqual("gamma", labels.Get(c).Text);
        Assert.IsTrue(registry.Destroy(c));
        Assert.AreEqual(0, labels.Count);
        Assert.AreEqual(0, velocities.Count);
        Assert.IsTrue(registry.Destroy(replacement));
    }

    [TestMethod]
    public void SparseComponentsSurviveCrossPageRemovalAndRegrowth()
    {
        var registry = new EntityRegistry();
        var ids = new EntityId[100_000];
        for (int i = 0; i < ids.Length; i++)
            ids[i] = registry.Create();

        var positions = registry.Components<Position>();
        positions.Add(ids[1023], new(1, 2));
        positions.Add(ids[1024], new(3, 4));
        positions.Add(ids[^1], new(5, 6));
        Assert.IsFalse(positions.Has(ids[4096]));
        Assert.IsTrue(positions.Remove(ids[1023]));
        Assert.AreEqual(new Position(5, 6), positions.Get(ids[^1]));
        positions.Set(ids[^1], new(7, 8));
        Assert.IsTrue(positions.Remove(ids[1024]));
        Assert.AreEqual(new Position(7, 8), positions.Get(ids[^1]));
        Assert.IsTrue(positions.Remove(ids[^1]));
        Assert.AreEqual(0, positions.Count);

        for (int i = 0; i < ids.Length; i++)
            positions.Add(ids[i], new(i, -i));
        for (int i = 0; i < ids.Length; i += 2)
            Assert.IsTrue(registry.Destroy(ids[i]));
        Assert.AreEqual(ids.Length / 2, positions.Count);
        for (int i = 0; i < ids.Length / 2; i++)
        {
            var fresh = registry.Create();
            Assert.IsFalse(positions.Has(fresh));
            positions.Set(fresh, new(fresh.Index, 42));
            ids[fresh.Index] = fresh;
        }
        Assert.AreEqual(ids.Length, positions.Count);
        for (int i = 0; i < ids.Length; i++)
            Assert.AreEqual(new Position(i, i % 2 == 0 ? 42 : -i), positions.Get(ids[i]));
    }
}

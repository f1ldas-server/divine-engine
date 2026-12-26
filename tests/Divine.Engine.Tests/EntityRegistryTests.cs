using Divine.Engine.Ecs;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Divine.Engine.Tests;

[TestClass]
public sealed class EntityRegistryTests
{
    [TestMethod]
    public void DefaultIsInvalidEvenWhenSlotZeroIsOccupied()
    {
        var registry = new EntityRegistry();
        Assert.AreEqual(0, registry.Count);
        Assert.AreEqual(default(EntityId), EntityId.None);
        Assert.IsFalse(registry.IsAlive(default));

        var first = registry.Create();
        Assert.AreEqual(0, first.Index);
        Assert.AreEqual(1u, first.Generation);
        Assert.AreNotEqual(EntityId.None, first);
        Assert.IsFalse(registry.Destroy(default));
        Assert.IsTrue(registry.IsAlive(first));
        Assert.AreEqual(1, registry.Count);
    }

    [TestMethod]
    public void RecyclingDoesNotReviveAnOldIdOrMoveItsNeighbors()
    {
        var registry = new EntityRegistry();
        var left = registry.Create();
        var old = registry.Create();
        var right = registry.Create();
        var copy = old;

        Assert.IsTrue(registry.Destroy(old));
        Assert.IsFalse(registry.IsAlive(copy));
        Assert.IsFalse(registry.Destroy(copy));
        Assert.AreEqual(2, registry.Count);

        var replacement = registry.Create();
        Assert.AreEqual(old.Index, replacement.Index);
        Assert.AreEqual(old.Generation + 1, replacement.Generation);
        Assert.AreNotEqual(old, replacement);
        Assert.IsFalse(registry.IsAlive(old));
        Assert.IsFalse(registry.Destroy(old));
        Assert.IsTrue(registry.IsAlive(replacement));
        Assert.IsTrue(registry.IsAlive(left));
        Assert.IsTrue(registry.IsAlive(right));
        Assert.AreEqual(3, registry.Count);
    }

    [TestMethod]
    public void EqualSlotNumbersInDifferentRegistriesRemainDistinctKeys()
    {
        var first = new EntityRegistry();
        var second = new EntityRegistry();
        var a = first.Create();
        var b = second.Create();
        Assert.AreEqual(a.Index, b.Index);
        Assert.AreEqual(a.Generation, b.Generation);
        Assert.AreNotEqual(a, b);
        Assert.IsFalse(first.IsAlive(b));
        Assert.IsFalse(second.Destroy(a));
        Assert.IsTrue(second.IsAlive(b));

        var names = new Dictionary<EntityId, string> { [a] = "first", [b] = "second" };
        var copy = a;
        Assert.AreEqual("first", names[copy]);
        Assert.AreEqual("second", names[b]);
        Assert.IsTrue(first.Destroy(a));
        Assert.IsFalse(names.ContainsKey(first.Create()));
    }

    [TestMethod]
    public void InvalidIndicesAndUnissuedGenerationsCannotMutateTheRegistry()
    {
        var registry = new EntityRegistry();
        var live = registry.Create();
        EntityId[] invalid = [
            new(live.RegistryId, -1, 1),
            new(live.RegistryId, int.MaxValue, 1),
            new(live.RegistryId, live.Index, 0),
            new(live.RegistryId, live.Index, live.Generation + 1)
        ];
        foreach (var id in invalid)
        {
            Assert.IsFalse(registry.IsAlive(id));
            Assert.IsFalse(registry.Destroy(id));
        }
        Assert.IsTrue(registry.IsAlive(live));
        Assert.AreEqual(1, registry.Count);
    }

    [TestMethod]
    public void RepeatedReuseKeepsAdvancingTheGeneration()
    {
        var registry = new EntityRegistry();
        var original = registry.Create();
        var current = original;
        for (int i = 0; i < 1000; i++)
        {
            Assert.IsTrue(registry.Destroy(current));
            Assert.AreEqual(0, registry.Count);
            current = registry.Create();
            Assert.AreEqual(original.Index, current.Index);
            Assert.IsFalse(registry.IsAlive(original));
        }
        Assert.AreEqual(1001u, current.Generation);
        Assert.AreEqual(1, registry.Count);
    }

    [TestMethod]
    public void LargePopulationReusesEveryFreedSlotExactlyOnce()
    {
        var registry = new EntityRegistry();
        var population = new EntityId[100_000];
        for (int i = 0; i < population.Length; i++)
            population[i] = registry.Create();

        for (int i = 0; i < population.Length; i += 2)
            Assert.IsTrue(registry.Destroy(population[i]));
        Assert.AreEqual(population.Length / 2, registry.Count);

        var reused = new bool[population.Length];
        for (int i = 0; i < population.Length / 2; i++)
        {
            var fresh = registry.Create();
            Assert.IsLessThan(population.Length, fresh.Index);
            Assert.IsFalse(reused[fresh.Index]);
            reused[fresh.Index] = true;
            Assert.IsTrue(registry.IsAlive(fresh));
        }
        for (int i = 0; i < population.Length; i++)
        {
            Assert.AreEqual(i % 2 == 0, reused[i]);
            Assert.AreEqual(i % 2 != 0, registry.IsAlive(population[i]));
        }
        Assert.AreEqual(population.Length, registry.Count);
    }
}

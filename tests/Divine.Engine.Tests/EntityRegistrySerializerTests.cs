using System.Text;
using System.Text.Json;
using Divine.Engine.Ecs;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Divine.Engine.Tests;

[TestClass]
public sealed class EntityRegistrySerializerTests
{
    private readonly record struct Label(string Text);
    private readonly record struct Link(EntityId Target);
    private readonly record struct Links(EntityId[] Targets);
    private readonly record struct Active;

    private struct Position
    {
        public int X;
        public int Y;
    }

    private sealed class UnusedSystem : IEcsSystem
    {
        public void Update(EntityRegistry registry, TimeSpan deltaTime) => Assert.Fail("Unexpected update.");
    }

    private static EntityRegistrySerializer Schema() => new EntityRegistrySerializer()
        .Register<Position>("position")
        .Register<Label>("label")
        .Register<Active>("active")
        .Register<Link>("link")
        .Register<Links>("links");

    private static string Encode(EntityRegistrySerializer serializer, EntityRegistry registry)
    {
        using var buffer = new MemoryStream();
        serializer.Serialize(registry, buffer);
        Assert.IsTrue(buffer.CanWrite);
        return Encoding.UTF8.GetString(buffer.ToArray());
    }

    private static EntityRegistry Decode(EntityRegistrySerializer serializer, string json)
    {
        using var buffer = new MemoryStream(Encoding.UTF8.GetBytes(json));
        var registry = serializer.Deserialize(buffer);
        Assert.IsTrue(buffer.CanRead);
        return registry;
    }

    [TestMethod]
    public void EmptyEntitiesSurviveAndRuntimeSystemsAndUnusedStoresStayOutOfTheFile()
    {
        var registry = new EntityRegistry();
        var serializer = new EntityRegistrySerializer();
        Assert.AreEqual(0, Decode(serializer, Encode(serializer, registry)).Count);
        registry.Create();
        registry.Create();
        registry.Destroy(registry.Create());
        registry.Components<Label>();
        registry.Systems.Add(new UnusedSystem());
        var json = Encode(serializer, registry);
        Assert.AreEqual("""{"version":1,"entities":[{},{}]}""", json);
        var restored = Decode(serializer, json);
        Assert.AreEqual(2, restored.Count);
        Assert.AreEqual(0, restored.Systems.Count);
        Assert.IsFalse(restored.Systems.IsInitialized);
        Assert.AreEqual(1, registry.Systems.Count);
    }

    [TestMethod]
    public void FieldsMarkersDefaultsAndUnicodeRoundTripWithStableComponentNames()
    {
        var registry = new EntityRegistry();
        var a = registry.Create();
        var b = registry.Create();
        registry.Components<Position>().Add(a, new Position { X = 3, Y = -7 });
        registry.Components<Label>().Add(a, new Label("Měsíc ☾"));
        registry.Components<Active>().Add(a, default);
        registry.Components<Position>().Add(b, default);

        var json = Encode(Schema(), registry);
        var reader = new EntityRegistrySerializer()
            .Register<Active>("active").Register<Label>("label").Register<Position>("position");
        var loaded = Decode(reader, json);
        var first = loaded.Query<Position, Active>().Single();
        var second = loaded.Query<Position>().Without<Active>().Single();
        Assert.AreEqual(new Position { X = 3, Y = -7 }, loaded.Components<Position>().Get(first));
        Assert.AreEqual("Měsíc ☾", loaded.Components<Label>().Get(first).Text);
        Assert.AreEqual(default(Position), loaded.Components<Position>().Get(second));
        Assert.IsFalse(loaded.Components<Label>().Has(second));
        Assert.IsFalse(loaded.IsAlive(a));
        Assert.AreEqual(json, Encode(reader, loaded));
    }

    [TestMethod]
    public void ReferencesAreLocalToEachLoadIncludingForwardCyclesSelfNoneAndEmptyTargets()
    {
        var registry = new EntityRegistry();
        var hole = registry.Create();
        var a = registry.Create();
        var released = registry.Create();
        registry.Destroy(released);
        var b = registry.Create();
        Assert.AreEqual(released.Index, b.Index);
        var empty = registry.Create();
        registry.Destroy(hole);
        registry.Components<Link>().Add(b, new(a));
        registry.Components<Link>().Add(a, new(b));
        registry.Components<Links>().Add(a, new([a, b, EntityId.None, empty]));

        var serializer = Schema();
        var json = Encode(serializer, registry);
        Assert.AreEqual("""{"version":1,"entities":[{"link":{"target":2},"links":{"targets":[1,2,0,3]}},{"link":{"target":1}},{}]}""", json);
        var first = Decode(serializer, json);
        var second = Decode(serializer, json);
        var owner = first.Query<Links>().Single();
        var other = first.Components<Link>().Get(owner).Target;
        var targets = first.Components<Links>().Get(owner).Targets;
        Assert.AreEqual(owner, first.Components<Link>().Get(other).Target);
        Assert.AreEqual(owner, targets[0]);
        Assert.AreEqual(other, targets[1]);
        Assert.AreEqual(EntityId.None, targets[2]);
        Assert.IsTrue(first.IsAlive(targets[3]));
        Assert.IsFalse(first.Components<Link>().Has(targets[3]));
        Assert.IsFalse(second.IsAlive(owner));
        Assert.IsFalse(first.IsAlive(a));
        Assert.AreEqual(json, Encode(serializer, second));
    }

    [TestMethod]
    public void RegistrationRejectsDuplicateTypesAndNamesAndMissingWriters()
    {
        var serializer = new EntityRegistrySerializer().Register<Label>("label");
        Assert.ThrowsExactly<ArgumentException>(() => serializer.Register<Active>(" "));
        Assert.ThrowsExactly<InvalidOperationException>(() => serializer.Register<Label>("other"));
        Assert.ThrowsExactly<InvalidOperationException>(() => serializer.Register<Active>("label"));
        var registry = new EntityRegistry();
        registry.Components<Active>().Add(registry.Create(), default);
        Assert.ThrowsExactly<InvalidOperationException>(() => Encode(serializer, registry));
        serializer.Register<Active>("active");
        Assert.AreEqual(1, Decode(serializer, Encode(serializer, registry)).Query<Active>().Count());
    }

    [TestMethod]
    public void UnknownVersionsNamesDuplicateKeysAndInvalidReferencesAreRejected()
    {
        var serializer = Schema();
        string[] invalid =
        [
            "null", "{", "{}", """{"entities":[]}""",
            """{"version":2,"entities":[]}""",
            """{"version":1,"entities":{},"extra":true}""",
            """{"version":1,"entities":[],"extra":true}""",
            """{"version":1,"version":1,"entities":[]}""",
            """{"version":1,"entities":[null]}""",
            """{"version":1,"entities":[{"Label":{}}]}""",
            """{"version":1,"entities":[{"active":{},"active":{}}]}""",
            """{"version":1,"entities":[{"active":null}]}""",
            """{"version":1,"entities":[{"position":{"x":1,"x":2}}]}""",
            """{"version":1,"entities":[{"position":{"z":5}}]}""",
            """{"version":1,"entities":[{"label":{"text":1}}]}""",
            """{"version":1,"entities":[{"link":{"target":-1}}]}""",
            """{"version":1,"entities":[{"link":{"target":2}}]}""",
            """{"version":1,"entities":[{"link":{"target":{"index":0,"generation":1}}}]}"""
        ];
        foreach (var json in invalid)
            Assert.Throws<JsonException>(() => Decode(serializer, json), json);
        Assert.AreEqual(0, Decode(serializer, """{"version":1,"entities":[]}""").Count);
    }

    [TestMethod]
    public void FailedSavePreservesPreviousFileAndRejectsStaleAndForeignReferences()
    {
        var folder = Directory.CreateTempSubdirectory();
        try
        {
            string path = Path.Combine(folder.FullName, "nested", "snapshot.json");
            var serializer = Schema();
            var registry = new EntityRegistry();
            var owner = registry.Create();
            var target = registry.Create();
            var links = registry.Components<Link>();
            links.Add(owner, new(target));
            serializer.Save(registry, path);
            byte[] original = File.ReadAllBytes(path);
            registry.Destroy(target);
            var replacement = registry.Create();
            Assert.AreEqual(target.Index, replacement.Index);
            Assert.Throws<JsonException>(() => serializer.Save(registry, path));
            links.Set(owner, new(new EntityRegistry().Create()));
            Assert.Throws<JsonException>(() => serializer.Save(registry, path));
            CollectionAssert.AreEqual(original, File.ReadAllBytes(path));
            Assert.HasCount(1, Directory.GetFiles(Path.GetDirectoryName(path)!));
            var loaded = serializer.Load(path);
            Assert.IsTrue(loaded.IsAlive(loaded.Components<Link>().Get(loaded.Query<Link>().Single()).Target));

            links.Set(owner, new(EntityId.None));
            serializer.Save(registry, path);
            var updated = serializer.Load(path);
            Assert.AreEqual(EntityId.None, updated.Components<Link>().Get(updated.Query<Link>().Single()).Target);
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    [TestMethod]
    public void LargeSnapshotBatchesStreamWritesAndReadsBackEveryComponent()
    {
        var registry = new EntityRegistry();
        var values = registry.Components<int>();
        for (int i = 0; i < 10_000; i++)
            values.Add(registry.Create(), i);

        var serializer = new EntityRegistrySerializer().Register<int>("value");
        using var stream = new CountingStream();
        serializer.Serialize(registry, stream);
        Assert.IsGreaterThan(1, stream.Writes);
        Assert.IsLessThan(100, stream.Writes);
        stream.Position = 0;
        var restored = serializer.Deserialize(stream);
        var loaded = restored.Components<int>();
        Assert.AreEqual(values.Count, loaded.Count);
        foreach (var id in restored.Query<int>())
            Assert.AreEqual(id.Index, loaded.Get(id));
    }

    private sealed class CountingStream : MemoryStream
    {
        public int Writes { get; private set; }

        public override void Write(ReadOnlySpan<byte> buffer)
        {
            Writes++;
            base.Write(buffer);
        }
    }

    [TestMethod]
    public void SparseStoresAndSlotTurnoverSurviveAcrossPageBoundaries()
    {
        var registry = new EntityRegistry();
        var positions = registry.Components<Position>();
        var ids = new EntityId[4097];
        for (int i = 0; i < ids.Length; i++)
        {
            ids[i] = registry.Create();
            if (i % 7 == 0)
                positions.Add(ids[i], new Position { X = i });
        }
        for (int i = 0; i < ids.Length; i += 3)
            registry.Destroy(ids[i]);
        for (int i = 0; i < 100; i++)
            positions.Add(registry.Create(), new Position { X = -i });

        var loaded = Decode(Schema(), Encode(Schema(), registry));
        Assert.AreEqual(registry.Count, loaded.Count);
        CollectionAssert.AreEquivalent(registry.Query<Position>().Select(positions.Get).ToArray(),
            loaded.Query<Position>().Select(loaded.Components<Position>().Get).ToArray());
    }
}

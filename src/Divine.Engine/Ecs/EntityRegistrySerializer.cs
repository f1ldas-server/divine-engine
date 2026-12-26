using System.Buffers;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace Divine.Engine.Ecs;

/// <summary>Versioned UTF-8 JSON snapshots of live entities and explicitly registered component data.</summary>
public sealed class EntityRegistrySerializer
{
    private const int Version = 1;
    private readonly Dictionary<Type, IComponentCodec> _byType = [];
    private readonly Dictionary<string, IComponentCodec> _byName = new(StringComparer.Ordinal);

    /// <summary>Give a component type a unique, case-sensitive name shared by the writer and reader.</summary>
    public EntityRegistrySerializer Register<T>(string name) where T : struct
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (_byType.ContainsKey(typeof(T)) || _byName.ContainsKey(name))
            throw new InvalidOperationException("Component types and snapshot names must each be unique.");

        var codec = new ComponentCodec<T>(name);
        _byType.Add(typeof(T), codec);
        _byName.Add(name, codec);
        return this;
    }

    /// <summary>Replace a snapshot file only after the new data has been written and flushed.</summary>
    public void Save(EntityRegistry registry, string path)
    {
        ArgumentNullException.ThrowIfNull(registry);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        AtomicFile.Write(Path.GetFullPath(path), stream => Serialize(registry, stream));
    }

    /// <summary>Read a file into a fresh registry. Systems must be registered by the host.</summary>
    public EntityRegistry Load(string path)
    {
        using var stream = File.OpenRead(path);
        return Deserialize(stream);
    }

    /// <summary>Write a complete snapshot at the stream's current position and leave the stream open.</summary>
    public void Serialize(EntityRegistry registry, Stream destination)
    {
        ArgumentNullException.ThrowIfNull(registry);
        ArgumentNullException.ThrowIfNull(destination);
        var stores = new List<(IComponentCodec Codec, IComponentStore Store)>();
        foreach (var (type, store) in registry.ComponentStores)
        {
            if (store.Count == 0)
                continue;
            if (!_byType.TryGetValue(type, out var codec))
                throw new InvalidOperationException($"Register component type {type} before saving.");
            stores.Add((codec, store));
        }
        stores.Sort(static (a, b) => string.CompareOrdinal(a.Codec.Name, b.Codec.Name));

        var entities = registry.GetLiveEntities();
        var options = CreateOptions(entities);
        // JsonSerializer flushes the writer after each component. Batch those flushes in memory
        // so saving a registry doesn't issue one synchronous file write per component.
        const int batchSize = 64 * 1024;
        var buffer = new ArrayBufferWriter<byte>();
        using var writer = new Utf8JsonWriter(buffer);
        writer.WriteStartObject();
        writer.WriteNumber("version", Version);
        writer.WriteStartArray("entities");
        foreach (var id in entities)
        {
            writer.WriteStartObject();
            foreach (var (codec, store) in stores)
                codec.Write(writer, store, id, options);
            writer.WriteEndObject();
            if (buffer.WrittenCount + writer.BytesPending >= batchSize)
            {
                writer.Flush();
                destination.Write(buffer.WrittenSpan);
                buffer.ResetWrittenCount();
            }
        }
        writer.WriteEndArray();
        writer.WriteEndObject();
        writer.Flush();
        destination.Write(buffer.WrittenSpan);
    }

    /// <summary>Read a complete snapshot without closing the stream or modifying an existing registry.</summary>
    public EntityRegistry Deserialize(Stream source)
    {
        ArgumentNullException.ThrowIfNull(source);
        using var document = JsonDocument.Parse(source, new JsonDocumentOptions { AllowDuplicateProperties = false });
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object ||
            !root.TryGetProperty("version", out var version) || version.ValueKind != JsonValueKind.Number ||
            !version.TryGetInt32(out int number) || number != Version)
            throw new JsonException("Missing or unsupported ECS snapshot version.");
        if (!root.TryGetProperty("entities", out var rows) || rows.ValueKind != JsonValueKind.Array ||
            root.EnumerateObject().Count() != 2)
            throw new JsonException("Expected only version and an entities array in the ECS snapshot.");

        // Create every target first so forward references and cycles resolve without placeholder IDs.
        var registry = new EntityRegistry();
        var entities = new EntityId[rows.GetArrayLength()];
        for (int i = 0; i < entities.Length; i++)
            entities[i] = registry.Create();

        var options = CreateOptions(entities);
        int index = 0;
        foreach (var row in rows.EnumerateArray())
        {
            var id = entities[index++];
            if (row.ValueKind != JsonValueKind.Object)
                throw new JsonException($"Expected an object for entity {index}.");
            foreach (var component in row.EnumerateObject())
            {
                if (!_byName.TryGetValue(component.Name, out var codec))
                    throw new JsonException($"Unknown component '{component.Name}' on entity {index}.");
                try
                {
                    codec.Read(registry, id, component.Value, options);
                }
                catch (JsonException error)
                {
                    throw new JsonException($"Invalid '{component.Name}' on entity {index}: {error.Message}", error);
                }
            }
        }
        return registry;
    }

    private static JsonSerializerOptions CreateOptions(EntityId[] entities) => new()
    {
        TypeInfoResolver = new DefaultJsonTypeInfoResolver(),
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        IncludeFields = true,
        AllowDuplicateProperties = false,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
        Converters = { new EntityReferenceConverter(entities) }
    };

    private interface IComponentCodec
    {
        string Name { get; }
        void Write(Utf8JsonWriter writer, IComponentStore store, EntityId id, JsonSerializerOptions options);
        void Read(EntityRegistry registry, EntityId id, JsonElement value, JsonSerializerOptions options);
    }

    private sealed class ComponentCodec<T>(string name) : IComponentCodec where T : struct
    {
        public string Name => name;

        public void Write(Utf8JsonWriter writer, IComponentStore store, EntityId id, JsonSerializerOptions options)
        {
            if (!((ComponentStore<T>)store).TryGet(id, out var value))
                return;
            writer.WritePropertyName(name);
            JsonSerializer.Serialize(writer, value, options);
        }

        public void Read(EntityRegistry registry, EntityId id, JsonElement value, JsonSerializerOptions options) =>
            registry.Components<T>().Add(id, value.Deserialize<T>(options));
    }

    // One-based row numbers are local to the document. Zero is reserved for EntityId.None.
    private sealed class EntityReferenceConverter(EntityId[] entities) : JsonConverter<EntityId>
    {
        private Dictionary<EntityId, int>? _numbers;

        public override EntityId Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            if (reader.TokenType != JsonTokenType.Number || !reader.TryGetInt32(out int number) ||
                number < 0 || number > entities.Length)
                throw new JsonException("Entity reference is outside this snapshot.");
            return number == 0 ? EntityId.None : entities[number - 1];
        }

        public override void Write(Utf8JsonWriter writer, EntityId value, JsonSerializerOptions options)
        {
            if (value == EntityId.None)
            {
                writer.WriteNumberValue(0);
                return;
            }
            if (_numbers is null)
            {
                _numbers = new Dictionary<EntityId, int>(entities.Length);
                for (int i = 0; i < entities.Length; i++)
                    _numbers.Add(entities[i], i + 1);
            }
            if (!_numbers.TryGetValue(value, out int number))
                throw new JsonException("Cannot save an entity reference to a destroyed or foreign entity.");
            writer.WriteNumberValue(number);
        }
    }
}

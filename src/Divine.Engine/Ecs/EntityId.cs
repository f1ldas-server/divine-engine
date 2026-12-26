namespace Divine.Engine.Ecs;

/// <summary>A runtime identity issued by one <see cref="EntityRegistry"/>.</summary>
public readonly record struct EntityId
{
    /// <summary>The default value never identifies a live entity.</summary>
    public static EntityId None => default;

    /// <summary>Zero-based slot. Keep the whole ID when referring to an entity across updates.</summary>
    public int Index { get; }

    /// <summary>Starts at one and changes each time the slot is reused.</summary>
    public uint Generation { get; }

    // Record equality and hashing include the issuing registry as well as the slot and generation.
    internal uint RegistryId { get; }

    internal EntityId(uint registryId, int index, uint generation)
    {
        RegistryId = registryId;
        Index = index;
        Generation = generation;
    }

    public override string ToString() => this == None ? "EntityId.None" : $"EntityId({RegistryId}, {Index}, {Generation})";
}

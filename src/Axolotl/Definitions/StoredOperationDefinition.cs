namespace Axolotl.Mesh;

/// <summary>
/// Represents a raw, versioned operation definition retrieved from storage.
/// </summary>
public sealed record StoredOperationDefinition
{
    /// <summary>
    /// Gets the storage-specific identifier.
    /// </summary>
    public required string Id { get; init; }

    /// <summary>
    /// Gets the serialized format identifier.
    /// </summary>
    public required string Format { get; init; }

    /// <summary>
    /// Gets the persisted definition content.
    /// </summary>
    public required string Content { get; init; }

    /// <summary>
    /// Gets the persisted revision used for cache invalidation and auditing.
    /// </summary>
    public long Revision { get; init; }

    /// <summary>
    /// Gets the UTC time at which the definition was last changed.
    /// </summary>
    public DateTimeOffset UpdatedAtUtc { get; init; }

    /// <summary>
    /// Gets optional storage metadata.
    /// </summary>
    public IReadOnlyDictionary<string, string> Metadata { get; init; } = new Dictionary<string, string>();
}

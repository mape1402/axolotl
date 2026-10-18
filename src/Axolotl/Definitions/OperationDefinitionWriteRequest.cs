namespace Axolotl.Mesh;

/// <summary>
/// Describes a raw operation definition to persist.
/// </summary>
public sealed record OperationDefinitionWriteRequest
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
    /// Gets optional storage metadata.
    /// </summary>
    public IReadOnlyDictionary<string, string> Metadata { get; init; } = new Dictionary<string, string>();
}

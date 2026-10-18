namespace Axolotl.Mesh.Storage.EntityFrameworkCore;

/// <summary>
/// Represents a persisted raw operation definition row.
/// </summary>
public sealed class OperationDefinitionEntity
{
    /// <summary>
    /// Gets or sets the storage-specific identifier.
    /// </summary>
    public required string Id { get; set; }

    /// <summary>
    /// Gets or sets the serialized format identifier.
    /// </summary>
    public required string Format { get; set; }

    /// <summary>
    /// Gets or sets the persisted operation content.
    /// </summary>
    public required string Content { get; set; }

    /// <summary>
    /// Gets or sets the monotonically increasing revision.
    /// </summary>
    public long Revision { get; set; }

    /// <summary>
    /// Gets or sets the UTC time at which the row was last modified.
    /// </summary>
    public DateTimeOffset UpdatedAtUtc { get; set; }

    /// <summary>
    /// Gets or sets serialized metadata.
    /// </summary>
    public required string MetadataJson { get; set; }
}
